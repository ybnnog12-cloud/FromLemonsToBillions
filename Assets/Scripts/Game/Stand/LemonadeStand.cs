using System;
using Lemons.Core.Economy;
using Lemons.Core.Minigames;
using Lemons.Core.Simulation;
using Lemons.Game.Audio;
using Lemons.Game.Customers;
using Lemons.Game.Player;
using UnityEngine;

namespace Lemons.Game.Stand
{
    /// <summary>
    /// El puesto de limonada: pone al jugador "a trabajar" detrás del mostrador y lleva el minijuego (§7.1)
    /// ronda a ronda mientras haya clientes. Toda la lógica de calidad está en LemonadeMinigame (Core).
    /// </summary>
    public sealed class LemonadeStand : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private CustomerManager customers;
        [SerializeField] private FirstPersonHands hands;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private Transform workPose;
        [SerializeField] private Transform juice;
        [SerializeField] private Renderer juiceRenderer;
        [SerializeField] private Transform lemon;
        [SerializeField] private Transform spoon;
        [SerializeField] private ParticleSystem splash;
        [SerializeField] private Color juiceSour = new Color(1f, 0.86f, 0.2f);
        [SerializeField] private Color juiceSweet = new Color(1f, 0.95f, 0.65f);
        [SerializeField] private float stickNotchesPerSecond = 9f;
        [SerializeField] private float pauseBetweenRounds = 0.7f;

        public bool Working { get; private set; }
        /// <summary>Ronda en curso; null mientras se espera a un cliente.</summary>
        public LemonadeMinigame Round { get; private set; }
        public Vector3 CounterPoint => workPose.position + workPose.forward * 0.9f;
        public bool IsOpen => Demand() > 0;

        /// <summary>Calidad e importe de cada venta manual terminada.</summary>
        public event Action<ManualQuality, bool> RoundFinished;
        public event Action<bool> WorkingChanged;

        private Vector3 juiceBaseScale, lemonBaseScale;
        private float camBlend, cooldown, squeezeSoundTimer;
        private bool skipFirstFrame;
        private MaterialPropertyBlock block;

        private void Awake()
        {
            juiceBaseScale = juice.localScale;
            lemonBaseScale = lemon.localScale;
            block = new MaterialPropertyBlock();
            ShowGlass(0, 0);
        }

        private double Demand()
        {
            var ctx = boot.Ctx;
            var def = ctx.Data.Business(boot.BusinessId);
            return EconomyModel.Demand(ctx.Data, def, ctx.Sim.State.Businesses[boot.BusinessId], ctx.Sim.State);
        }

        /// <summary>Ponerse tras el mostrador. Devuelve false si está cerrado.</summary>
        public bool BeginWork()
        {
            if (Working) return true;
            if (!IsOpen && !customers.CustomerAtCounter) return false;
            Working = true;
            customers.PlayerServing = true;
            camBlend = 0;
            cooldown = 0;
            skipFirstFrame = true;
            player.Suspend(true);
            boot.Input.UseMinigame();
            WorkingChanged?.Invoke(true);
            return true;
        }

        public void EndWork()
        {
            if (!Working) return;
            Working = false;
            customers.PlayerServing = false;
            Round = null;
            ShowGlass(0, 0);
            hands.SetMode(HandsMode.Idle);
            boot.Input.UseGameplay();
            player.Suspend(false);
            WorkingChanged?.Invoke(false);
        }

        private void Update()
        {
            if (!Working || boot.Paused) return;
            var head = player.Camera.transform;
            camBlend = Mathf.Min(1, camBlend + Time.deltaTime * 4f);
            head.position = Vector3.Lerp(head.position, workPose.position, camBlend);
            head.rotation = Quaternion.Slerp(head.rotation, workPose.rotation, camBlend);

            if (skipFirstFrame) { skipFirstFrame = false; return; }
            var input = boot.Input;
            if (input.Leave.WasPressedThisFrame()) { EndWork(); return; }

            if (Round == null)
            {
                cooldown -= Time.deltaTime;
                if (cooldown <= 0 && customers.CustomerAtCounter) StartRound();
                return;
            }

            bool held = input.Squeeze.IsPressed();
            double notches = input.StirNotches(Time.deltaTime, stickNotchesPerSecond);
            var phaseBefore = Round.Phase;
            Round.Update(Time.deltaTime, held, notches);
            if (phaseBefore != LemonadePhase.Squeeze && input.Confirm.WasPressedThisFrame()) Round.Confirm();
            if (input.Skip.WasPressedThisFrame()) Round.Skip();

            Feedback(held && Round.Phase == LemonadePhase.Squeeze, notches);
            if (Round.Phase == LemonadePhase.Done) Finish();
        }

        private void StartRound()
        {
            var ctx = boot.Ctx;
            var def = ctx.Data.Business(boot.BusinessId);
            var st = ctx.Sim.State.Businesses[boot.BusinessId];
            var c = ctx.Data.Economy;
            // Las mejoras de estación también aceleran el trabajo manual (anotado en DECISIONES).
            Round = new LemonadeMinigame(Lemons.Core.Shop.ShopModel.Eased(ctx.Data.Minigames.Lemonade, Lemons.Core.Shop.ShopModel.Ease(ctx.Data, ctx.Sim.State, boot.BusinessId)),
                EconomyModel.LevelSpeedMult(c, def.Stations[0], st.Stations[0].Level),
                EconomyModel.LevelSpeedMult(c, def.Stations[1], st.Stations[1].Level));
            ShowGlass(0, 0);
            hands.SetMode(HandsMode.Squeeze);
        }

        private void Feedback(bool squeezing, double notches)
        {
            ShowGlass((float)Round.Juice, (float)Round.Sugar);
            float squash = squeezing ? 0.75f + 0.08f * Mathf.Sin(Time.time * 30f) : 1f;
            lemon.localScale = new Vector3(lemonBaseScale.x * (2 - squash) * 0.5f + lemonBaseScale.x * 0.5f, lemonBaseScale.y * squash, lemonBaseScale.z);
            if (squeezing)
            {
                squeezeSoundTimer -= Time.deltaTime;
                if (squeezeSoundTimer <= 0) { sfx.Play(Sfx.Squeeze, 0.7f); squeezeSoundTimer = 0.28f; }
                if (splash != null && !splash.isEmitting) splash.Play();
            }
            else if (splash != null && splash.isEmitting) splash.Stop();

            if (notches > 0)
            {
                spoon.Rotate(Vector3.up, (float)notches * 40f, Space.Self);
                sfx.Play(Sfx.Stir, 0.6f);
            }

            hands.SetMode(Round.Phase switch
            {
                LemonadePhase.Squeeze => squeezing ? HandsMode.Squeezing : HandsMode.Squeeze,
                LemonadePhase.Sweeten => notches > 0 ? HandsMode.Stirring : HandsMode.Stir,
                _ => HandsMode.Serve,
            });
        }

        private void Finish()
        {
            var quality = Round.Quality;
            bool spilled = Round.Spilled;
            Round = null;
            if (splash != null) splash.Stop();
            boot.Ctx.Sim.Execute(new ManualSaleCommand { BusinessId = boot.BusinessId, Quality = quality });
            customers.ServeFront();
            sfx.Play(Sfx.Serve);
            sfx.Play(quality == ManualQuality.Perfect ? Sfx.CashBig : Sfx.Cash);
            hands.Celebrate();
            ShowGlass(0, 0);
            cooldown = pauseBetweenRounds;
            RoundFinished?.Invoke(quality, spilled);
        }

        private void ShowGlass(float juiceAmount, float sugar)
        {
            float fill = Mathf.Clamp01(juiceAmount);
            juice.gameObject.SetActive(fill > 0.01f);
            juice.localScale = new Vector3(juiceBaseScale.x, juiceBaseScale.y * Mathf.Max(0.01f, fill), juiceBaseScale.z);
            block.SetColor("_BaseColor", Color.Lerp(juiceSour, juiceSweet, Mathf.Clamp01(sugar)));
            juiceRenderer.SetPropertyBlock(block);
        }
    }
}
