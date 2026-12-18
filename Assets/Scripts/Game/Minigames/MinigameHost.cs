using System;
using Lemons.Core.Economy;
using Lemons.Core.Minigames;
using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.City;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Minigames
{
    /// <summary>
    /// Lleva los minijuegos de los negocios 2-6 (§7): pone al jugador tras el mostrador del local, saca una ronda por
    /// cliente y la juega con el cursor (ratón o stick). E vende sin minijuego (venta básica sin propina, §7) y el
    /// botón derecho (B) suelta la estación. Las reglas y la calidad están en Lemons.Core.Minigames.
    /// </summary>
    public sealed class MinigameHost : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private FirstPersonHands hands;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private float cursorSpeed = 0.9f;
        [SerializeField] private float pauseBetweenRounds = 0.6f;

        public bool Working { get; private set; }
        public VenueView Venue { get; private set; }
        public IManualMinigame Round { get; private set; }
        public string BusinessId => Venue != null ? Venue.BusinessId : null;
        /// <summary>Cursor en el tablero (0-1, y hacia abajo).</summary>
        public Vector2 Cursor => cursor;

        public event Action<bool> WorkingChanged;
        /// <summary>Venta terminada: local, calidad y un comentario opcional del cliente (ya traducido).</summary>
        public event Action<VenueView, ManualQuality, string> RoundFinished;

        private Vector2 cursor = new Vector2(0.5f, 0.5f);
        private Vector2 lastMouse;
        private bool skipFirstFrame;
        private float camBlend, cooldown, feedbackUntil;
        private int tacoCombo, dragCorner = -1, gymAttempt;
        private Vector2 dragFrom;
        private ulong seed = 0x51u;

        private MinigameOverlayView Overlay => hud.Minigame;

        public bool IsOpen(VenueView v)
        {
            var ctx = boot.Ctx;
            if (!ctx.Sim.TryGetBusiness(v.BusinessId, out var def, out var st)) return false;
            return EconomyModel.Demand(ctx.Data, def, st, ctx.Sim.State) > 0;
        }

        /// <summary>Ponerse tras el mostrador de un local. Devuelve false si está cerrado y no queda nadie.</summary>
        public bool Begin(VenueView v)
        {
            if (Working) return true;
            if (v == null || !v.IsOpen) return false;
            if (!IsOpen(v) && (v.Customers == null || !v.Customers.CustomerAtCounter))
            {
                hud.Notify(Loc.T("notif.closedNow", Loc.T("biz." + v.BusinessId)));
                sfx.Play(Sfx.Error);
                return false;
            }
            Venue = v;
            Working = true;
            if (v.Customers != null) v.Customers.PlayerServing = true;
            Round = null;
            camBlend = 0;
            cooldown = 0;
            skipFirstFrame = true;
            cursor = new Vector2(0.5f, 0.5f);
            player.Suspend(true);
            boot.Input.UseMinigame();
            FirstPersonController.LockCursor(false);
            UnityEngine.Cursor.visible = false;
            Overlay.SetIngredients(boot.Ctx.Data.Minigames.Tacos.Ingredients);
            Overlay.Show(true);
            WorkingChanged?.Invoke(true);
            return true;
        }

        public void End()
        {
            if (!Working) return;
            Working = false;
            if (Venue != null && Venue.Customers != null) Venue.Customers.PlayerServing = false;
            Venue = null;
            Round = null;
            dragCorner = -1;
            hands.SetMode(HandsMode.Idle);
            Overlay.Show(false);
            boot.Input.UseGameplay();
            player.Suspend(false);
            FirstPersonController.LockCursor(true);
            WorkingChanged?.Invoke(false);
        }

        private void Update()
        {
            if (!Working || boot.Paused) return;
            var head = player.Camera.transform;
            var pose = Venue.WorkPose;
            if (pose != null)
            {
                camBlend = Mathf.Min(1, camBlend + Time.deltaTime * 4f);
                head.position = Vector3.Lerp(head.position, pose.position, camBlend);
                head.rotation = Quaternion.Slerp(head.rotation, pose.rotation, camBlend);
            }
            // Si se abre el panel de gestión, el cursor del sistema lo usa el panel.
            if (!hud.Management.IsOpen) UnityEngine.Cursor.visible = false;

            if (skipFirstFrame) { skipFirstFrame = false; return; }
            var input = boot.Input;
            if (input.Leave.WasPressedThisFrame()) { End(); return; }
            MoveCursor(input);

            if (Round == null)
            {
                cooldown -= Time.deltaTime;
                if (cooldown <= 0 && Venue.Customers != null && Venue.Customers.CustomerAtCounter) StartRound();
                UpdateTexts();
                Overlay.SetCursor(cursor, 1);
                return;
            }

            if (input.Skip.WasPressedThisFrame()) { Finish(ManualQuality.Skipped, 0, 0, null); return; }
            Play(input);
            Round.Tick(Time.deltaTime);
            if (Time.time > feedbackUntil) Overlay.SetFeedback(null, true);
            UpdateTexts();
            Overlay.SetCursor(cursor, 1f - (float)(Round.Elapsed / MaxSeconds()));
            if (Round != null && Round.Done) Complete();
        }

        /// <summary>Solo para capturas de desarrollo: empieza una ronda aunque no haya cliente.</summary>
        internal void ForceRound()
        {
            skipFirstFrame = false;
            camBlend = 1;
            if (Round == null) StartRound();
        }

        /// <summary>Solo para capturas de desarrollo: deja la ronda a medias para que se vea algo.</summary>
        internal void DemoProgress()
        {
            switch (Round)
            {
                case TacosMinigame t:
                    t.Add(t.Order[0]);
                    if (t.Order.Count > 1) t.Add(t.Order[1]);
                    Overlay.SetGame(BusinessId, Round);
                    cursor = MinigameOverlayView.TacoBin(2).center;
                    break;
                case CarWashMinigame c:
                    for (float u = 0.05f; u < 0.6f; u += 0.03f)
                        for (float v = 0.2f; v < 0.8f; v += 0.05f) c.Brush(u, v);
                    cursor = new Vector2(0.6f, 0.5f);
                    break;
                case LatteMinigame l:
                    for (int i = 0; i < l.Template.Count * 2 / 3; i++) l.AddPoint(l.Template[i].x + 0.01, l.Template[i].y);
                    cursor = new Vector2((float)l.Template[l.Template.Count * 2 / 3].x, (float)l.Template[l.Template.Count * 2 / 3].y);
                    break;
                case HotelMinigame h:
                    h.Pull(0, 1);
                    h.Pull(1, 0.5);
                    cursor = MinigameOverlayView.HotelCorner(2);
                    break;
            }
        }

        private void MoveCursor(Lemons.Game.Input.LemonsInput input)
        {
            var mouse = input.Point.ReadValue<Vector2>();
            var stick = input.PointStick.ReadValue<Vector2>();
            if (stick.sqrMagnitude > 0.04f)
            {
                cursor += new Vector2(stick.x, -stick.y) * cursorSpeed * Time.deltaTime;
            }
            else if ((mouse - lastMouse).sqrMagnitude > 1f && Overlay.ScreenToBoard(mouse, out var uv))
            {
                cursor = uv;
            }
            lastMouse = mouse;
            cursor = new Vector2(Mathf.Clamp(cursor.x, -0.05f, 1.05f), Mathf.Clamp(cursor.y, -0.05f, 1.05f));
        }

        private double MaxSeconds()
        {
            var m = boot.Ctx.Data.Minigames;
            return Round switch
            {
                TacosMinigame _ => m.Tacos.MaxSeconds,
                CarWashMinigame _ => m.CarWash.MaxSeconds,
                LatteMinigame _ => m.Latte.MaxSeconds,
                GymMinigame _ => m.Gym.MaxSeconds,
                HotelMinigame _ => m.Hotel.MaxSeconds,
                _ => 20,
            };
        }

        private void StartRound()
        {
            var m = boot.Ctx.Data.Minigames;
            // Las herramientas del bazar abren las zonas del minijuego (§11.3).
            double ease = Lemons.Core.Shop.ShopModel.Ease(boot.Ctx.Data, boot.Ctx.Sim.State, BusinessId);
            seed = seed * 6364136223846793005UL + 1442695040888963407UL ^ (ulong)(Time.frameCount + 1);
            Round = BusinessId switch
            {
                "tacos" => new TacosMinigame(Lemons.Core.Shop.ShopModel.Eased(m.Tacos, ease), seed, tacoCombo),
                "carwash" => new CarWashMinigame(Lemons.Core.Shop.ShopModel.Eased(m.CarWash, ease), seed),
                "cafe" => new LatteMinigame(Lemons.Core.Shop.ShopModel.Eased(m.Latte, ease), seed),
                "gym" => new GymMinigame(Lemons.Core.Shop.ShopModel.Eased(m.Gym, ease), seed),
                "hotel" => new HotelMinigame(Lemons.Core.Shop.ShopModel.Eased(m.Hotel, ease)),
                _ => null,
            };
            if (Round == null) return;
            gymAttempt = 0;
            dragCorner = -1;
            var names = new string[m.Tacos.Ingredients.Count];
            for (int i = 0; i < names.Length; i++) names[i] = Loc.T("ingredient." + m.Tacos.Ingredients[i]);
            Overlay.SetGame(BusinessId, Round, names, Loc.T("mg2.serveButton"));
            hands.SetMode(Round switch
            {
                TacosMinigame _ => HandsMode.Tap,
                CarWashMinigame _ => HandsMode.Scrub,
                LatteMinigame _ => HandsMode.Draw,
                HotelMinigame _ => HandsMode.Pull,
                _ => HandsMode.Serve,
            });
            if (Round is GymMinigame g) Feedback(Loc.T("gym.excuse." + g.Excuse), false, 99f);
        }

        private void Play(Lemons.Game.Input.LemonsInput input)
        {
            bool down = input.Press.WasPressedThisFrame();
            bool held = input.Press.IsPressed();
            switch (Round)
            {
                case TacosMinigame t:
                    if (!down) break;
                    int bin = MinigameOverlayView.TacoBinAt(cursor, boot.Ctx.Data.Minigames.Tacos.Ingredients.Count);
                    if (bin < 0) break;
                    bool ok = t.Add(boot.Ctx.Data.Minigames.Tacos.Ingredients[bin]);
                    hands.Poke();
                    sfx.Play(ok ? Sfx.Click : Sfx.Error);
                    if (!ok) Feedback(Loc.T("tacos.wrong"), false);
                    Overlay.SetGame(BusinessId, Round);
                    break;
                case CarWashMinigame c:
                    hands.SetMode(held ? HandsMode.Scrubbing : HandsMode.Scrub);
                    if (!held) break;
                    var before = c.Phase;
                    c.Brush(cursor.x, cursor.y);
                    if (Time.frameCount % 8 == 0) sfx.Play(Sfx.Pour, 0.35f);
                    if (before == WashPhase.Soap && c.Phase == WashPhase.Rinse) { Feedback(Loc.T("wash.rinseNow"), true); sfx.Play(Sfx.Stir); }
                    break;
                case LatteMinigame l:
                    hands.SetMode(held ? HandsMode.Drawing : HandsMode.Draw);
                    if (down && MinigameOverlayView.LatteServeButton.Contains(cursor)) { l.Serve(); break; }
                    if (held && !MinigameOverlayView.LatteServeButton.Contains(cursor)) l.AddPoint(cursor.x, cursor.y);
                    break;
                case GymMinigame g:
                    if (!down && !input.Confirm.WasPressedThisFrame()) break;
                    bool hit = g.Stop();
                    hands.Poke();
                    gymAttempt++;
                    sfx.Play(hit ? Sfx.Cash : Sfx.Error);
                    string line = Loc.T(hit ? "gym.hit." + (gymAttempt % 4) : "gym.miss." + (gymAttempt % 3));
                    if (!g.Done) line += "\n" + Loc.T("gym.excuse." + g.Excuse);
                    Feedback(line, hit, 99f);
                    break;
                case HotelMinigame ho:
                    if (ho.Phase == HotelPhase.Chocolate)
                    {
                        if (down) { ho.Place(); hands.Poke(); sfx.Play(Sfx.Serve); }
                        break;
                    }
                    if (down)
                    {
                        dragCorner = -1;
                        for (int i = 0; i < 4; i++)
                            if (!ho.CornerDone(i) && (MinigameOverlayView.HotelCorner(i) - cursor).magnitude < 0.12f) dragCorner = i;
                        dragFrom = cursor;
                    }
                    hands.SetMode(held && dragCorner >= 0 ? HandsMode.Pulling : HandsMode.Pull);
                    if (!held) { dragCorner = -1; break; }
                    if (dragCorner >= 0)
                    {
                        float outward = Vector2.Dot(cursor - dragFrom, MinigameOverlayView.HotelOutward(dragCorner));
                        if (outward > 0) { ho.Pull(dragCorner, outward * 6f); dragFrom = cursor; }
                        if (ho.CornerDone(dragCorner)) { sfx.Play(Sfx.Stir); dragCorner = -1; }
                    }
                    break;
            }
        }

        private void Feedback(string text, bool good, float seconds = 1.2f)
        {
            Overlay.SetFeedback(text, good);
            feedbackUntil = Time.time + seconds;
        }

        private void Complete()
        {
            var q = Round.Quality;
            double tip = 0;
            int rep = 0;
            string comment = null;
            switch (Round)
            {
                case TacosMinigame t:
                    tacoCombo = t.ComboAfter;
                    tip = t.ComboTip;
                    if (tacoCombo > 1) comment = Loc.T("tacos.combo", tacoCombo);
                    break;
                case LatteMinigame _:
                    comment = Loc.T("latte.comment." + q.ToString().ToLowerInvariant() + "." + UnityEngine.Random.Range(0, 3));
                    break;
                case GymMinigame g:
                    rep = g.ReputationDelta(boot.Ctx.Sim.State.Reputation);
                    comment = Loc.T(q == ManualQuality.Perfect ? "gym.retained" : q == ManualQuality.Skipped ? "gym.escaped" : "gym.halfRetained");
                    break;
            }
            Finish(q, tip, rep, comment);
        }

        private void Finish(ManualQuality q, double tip, int rep, string comment)
        {
            if (Round is TacosMinigame && q == ManualQuality.Skipped) tacoCombo = 0;
            Round = null;
            dragCorner = -1;
            boot.Ctx.Sim.Execute(new ManualSaleCommand { BusinessId = Venue.BusinessId, Quality = q, ExtraTip = tip, ReputationDelta = rep });
            Venue.Customers?.ServeFront();
            sfx.Play(Sfx.Serve);
            sfx.Play(q == ManualQuality.Perfect ? Sfx.CashBig : Sfx.Cash);
            hands.Celebrate();
            cooldown = pauseBetweenRounds;
            Overlay.SetGame(BusinessId, null);
            Overlay.SetFeedback(null, true);
            RoundFinished?.Invoke(Venue, q, comment);
        }

        private void UpdateTexts()
        {
            var input = boot.Input;
            string leave = Loc.T("mg.leave", input.LeaveKey);
            string title = Loc.T("biz." + BusinessId);
            if (Round == null)
            {
                Overlay.SetTexts(title, Loc.T(IsOpen(Venue) ? "mg.noCustomer" : "mg.closed"), leave);
                return;
            }
            string press = input.PressKey;
            string hint = Round switch
            {
                TacosMinigame t => Loc.T("mg2.tacos", press) + (tacoCombo > 0 ? "  " + Loc.T("tacos.comboNow", tacoCombo) : ""),
                CarWashMinigame c => Loc.T(c.Phase == WashPhase.Soap ? "mg2.soap" : "mg2.rinse", press),
                LatteMinigame l => Loc.T("mg2.latte", press, Loc.T("latte.shape." + l.Shape)),
                GymMinigame _ => Loc.T("mg2.gym", press),
                HotelMinigame ho => Loc.T(ho.Phase == HotelPhase.Corners ? "mg2.corners" : "mg2.chocolate", press),
                _ => "",
            };
            Overlay.SetTexts(title, hint, Loc.T("mg2.skip", input.SkipKey) + "   " + leave);
        }
    }
}
