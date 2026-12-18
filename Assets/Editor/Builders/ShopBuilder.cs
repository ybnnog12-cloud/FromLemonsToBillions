using System.Collections.Generic;
using Lemons.Core.Data;
using Lemons.Game;
using Lemons.Game.Audio;
using Lemons.Game.City;
using Lemons.Game.Rendering;
using Lemons.Game.Shop;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Bazar El Chollo (§11.3): tienda abierta a la Calle Mayor con una estantería de 8 × 3 huecos, un artículo por
    /// hueco. Cada artículo tiene además su sitio en el mundo (su local o tus manos), apagado hasta que se compra.
    /// Todas las formas salen de aquí: <see cref="Model"/> construye cada artículo a su tamaño real.
    /// </summary>
    public sealed class ShopBuilder
    {
        private const int Columns = 8;
        private const float SlotWidth = 0.85f;
        private static readonly float[] BoardHeights = { 1.7f, 1.0f, 0.3f };

        private readonly BuildKit kit;
        private readonly GameBootstrap boot;
        private readonly HudPresenter hud;
        private readonly SfxPlayer sfx;
        private readonly ShopData shop;

        public Confetti Confetti { get; private set; }
        public readonly List<ShopShelfItem> Shelf = new List<ShopShelfItem>();
        public readonly List<ShopItemView> Views = new List<ShopItemView>();

        public ShopBuilder(BuildKit kit, GameBootstrap boot, HudPresenter hud, SfxPlayer sfx, ShopData shop)
        {
            this.kit = kit;
            this.boot = boot;
            this.hud = hud;
            this.sfx = sfx;
            this.shop = shop;
        }

        private Material M(string name, Color c, float rim = 0.2f, float spec = 0.15f) => kit.Mat("Shop_" + name, c, rim, spec);

        private GameObject P(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3? euler = null) =>
            kit.Part(name, parent, mesh, mat, pos, euler);

        // ------------------------------------------------------------------ confeti

        public Confetti BuildConfetti(Transform parent)
        {
            var go = BuildKit.Empty("Confetti", parent, Vector3.zero);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 1.8f;
            main.startSpeed = 0;
            main.gravityModifier = 0.9f;
            main.maxParticles = 600;
            main.startRotation3D = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.6f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = kit.Box(new Vector3(1f, 0.15f, 0.6f), 0f);
            r.alignment = ParticleSystemRenderSpace.World;
            string path = BuildKit.Generated + "/Materials/Confetti.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Confetti = go.AddComponent<Confetti>();
            return Confetti;
        }

        // ------------------------------------------------------------------ tienda

        /// <summary>El bazar en su tesela. En el marco local, +z da a la calle y la acera está en z = 0.</summary>
        public Transform Bazaar(Transform parent, CityBuilder city, VenueDef v)
        {
            var (pos, rot) = VenueBuilder.Frame(city, v);
            var root = BuildKit.Empty("BazarElChollo", parent, Vector3.zero).transform;
            root.SetPositionAndRotation(pos, rot);

            var wall = M("Wall", new Color(0.98f, 0.62f, 0.3f));
            var trim = M("Trim", new Color(0.99f, 0.95f, 0.85f));
            var floor = M("Floor", new Color(0.86f, 0.8f, 0.7f), 0.05f, 0.05f);
            var roof = M("Roof", new Color(0.55f, 0.3f, 0.25f));
            var wood = M("Wood", new Color(0.72f, 0.5f, 0.3f), 0.1f, 0.05f);
            var red = M("Red", new Color(0.9f, 0.22f, 0.2f));
            var white = M("White", new Color(0.99f, 0.98f, 0.95f), 0.1f, 0.05f);
            var yellow = M("Yellow", new Color(1f, 0.85f, 0.15f), 0.3f, 0.2f);

            var cols = BuildKit.Empty("Colliders", root, Vector3.zero);
            void Solid(string name, Vector3 size, Material mat, Vector3 at)
            {
                P(name, root, kit.Box(size, 0.04f), mat, at);
                var bc = cols.AddComponent<BoxCollider>();
                bc.center = at;
                bc.size = size;
            }

            P("Floor", root, kit.Box(new Vector3(8.8f, 0.1f, 7.2f), 0.02f), floor, new Vector3(0, -0.03f, -4.2f));
            Solid("BackWall", new Vector3(9.0f, 4.2f, 0.3f), wall, new Vector3(0, 2.1f, -7.8f));
            // Por dentro, pared crema con zócalo para que la estantería destaque.
            P("InnerBack", root, kit.Box(new Vector3(8.6f, 4.0f, 0.04f), 0.01f), M("Inner", new Color(0.98f, 0.93f, 0.8f), 0.1f, 0.05f), new Vector3(0, 2.0f, -7.63f));
            foreach (int k in new[] { -1, 1 })
                P("InnerSide", root, kit.Box(new Vector3(0.04f, 4.0f, 6.9f), 0.01f), M("Inner", new Color(0.98f, 0.93f, 0.8f), 0.1f, 0.05f), new Vector3(k * 4.28f, 2.0f, -4.2f));
            P("Baseboard", root, kit.Box(new Vector3(8.6f, 0.25f, 0.06f), 0.01f), roof, new Vector3(0, 0.12f, -7.6f));
            Solid("WallL", new Vector3(0.3f, 4.2f, 7.2f), wall, new Vector3(-4.45f, 2.1f, -4.2f));
            Solid("WallR", new Vector3(0.3f, 4.2f, 7.2f), wall, new Vector3(4.45f, 2.1f, -4.2f));
            P("Facade", root, kit.Box(new Vector3(9.2f, 0.9f, 0.3f), 0.04f), wall, new Vector3(0, 3.75f, -0.6f));
            P("Roof", root, kit.Box(new Vector3(9.4f, 0.2f, 7.6f), 0.04f), roof, new Vector3(0, 4.25f, -4.2f));
            P("Skirting", root, kit.Box(new Vector3(9.25f, 0.12f, 0.32f), 0.02f), trim, new Vector3(0, 3.28f, -0.6f));
            // Toldo a rayas rojas y blancas sobre la entrada.
            var stripe = kit.Box(new Vector3(0.6f, 0.05f, 1.4f), 0.01f);
            for (int i = 0; i < 15; i++)
                P("Awning", root, stripe, i % 2 == 0 ? red : white, new Vector3(-4.2f + i * 0.6f, 3.05f, 0.05f), new Vector3(-15, 0, 0));

            // Letrero: tablero amarillo con un limón y una etiqueta de precio; se lee al mirarlo.
            var sign = BuildKit.Empty("Sign", root, new Vector3(0, 3.75f, -0.42f));
            P("Board", sign.transform, kit.Box(new Vector3(4.2f, 0.7f, 0.08f), 0.03f), yellow, Vector3.zero);
            P("Lemon", sign.transform, kit.Ball(0.28f, new Vector3(1.3f, 1, 0.6f)), M("Lemon", new Color(1f, 0.9f, 0.2f), 0.35f, 0.3f), new Vector3(-1.6f, 0, 0.1f));
            P("Tag", sign.transform, kit.Box(new Vector3(0.6f, 0.4f, 0.05f), 0.02f), red, new Vector3(1.6f, 0, 0.07f), new Vector3(0, 0, 12));
            P("TagHole", sign.transform, kit.Cyl(0.05f, 0.06f, 10), white, new Vector3(1.38f, 0.08f, 0.1f), new Vector3(90, 0, 0));
            for (int i = 0; i < 4; i++)
                P("Stripe", sign.transform, kit.Box(new Vector3(0.38f, 0.08f, 0.04f), 0.01f), red, new Vector3(-0.75f + i * 0.5f, 0, 0.06f));
            var signCol = sign.AddComponent<BoxCollider>();
            signCol.size = new Vector3(4.2f, 0.7f, 0.2f);
            sign.AddComponent<OutlineHighlight>();
            Wire.Set(sign.AddComponent<InfoSign>(), ("hud", hud), ("key", "shop.name"), ("detailKey", "shop.detail"));
            Wire.Set(root.gameObject.AddComponent<BazaarHint>(), ("boot", boot), ("hud", hud));

            // Caja registradora a la izquierda de la entrada.
            Solid("Till", new Vector3(1.6f, 1.0f, 0.7f), wood, new Vector3(-3.4f, 0.5f, -2.0f));
            P("Register", root, kit.Box(new Vector3(0.45f, 0.3f, 0.35f), 0.04f), M("Register", new Color(0.3f, 0.32f, 0.36f)), new Vector3(-3.4f, 1.15f, -2.0f));
            P("RegisterScreen", root, kit.Box(new Vector3(0.3f, 0.14f, 0.03f), 0.01f), M("Screen", new Color(0.4f, 0.9f, 0.6f), 0.4f, 0.4f), new Vector3(-3.4f, 1.36f, -1.9f), new Vector3(-20, 0, 0));

            // Estantería del fondo: montantes, baldas y un artículo por hueco.
            float width = Columns * SlotWidth;
            for (int c = 0; c <= Columns; c++)
                Solid("Upright", new Vector3(0.06f, 2.3f, 0.5f), wood, new Vector3(-width / 2 + c * SlotWidth, 1.15f, -7.35f));
            foreach (float h in BoardHeights)
                P("Board", root, kit.Box(new Vector3(width + 0.06f, 0.05f, 0.52f), 0.01f), wood, new Vector3(0, h, -7.35f));
            P("ShelfTop", root, kit.Box(new Vector3(width + 0.1f, 0.06f, 0.55f), 0.01f), wood, new Vector3(0, 2.33f, -7.35f));

            for (int i = 0; i < shop.Items.Count && i < Columns * BoardHeights.Length; i++)
            {
                int col = i % Columns, row = i / Columns;
                var slot = new Vector3(-width / 2 + (col + 0.5f) * SlotWidth, BoardHeights[row] + 0.025f, -7.3f);
                Shelf.Add(Slot(root, shop.Items[i], slot));
            }
            return root;
        }

        private ShopShelfItem Slot(Transform root, ShopItemDef it, Vector3 at)
        {
            var go = BuildKit.Empty("Slot_" + it.Id, root, at);
            var model = Model(it.Id, go.transform);
            FitInto(model, new Vector3(0.6f, 0.55f, 0.42f));
            // Etiqueta de precio con el color del negocio en el canto de la balda.
            P("PriceTag", go.transform, kit.Box(new Vector3(0.28f, 0.09f, 0.02f), 0.01f), M("Tag_" + (it.BusinessId ?? "you"), TagColor(it.BusinessId)), new Vector3(0, -0.035f, 0.27f));
            var padlock = BuildKit.Empty("Padlock", go.transform, new Vector3(0, 0.22f, 0.2f));
            var steel = M("Steel", new Color(0.6f, 0.62f, 0.66f), 0.3f, 0.5f);
            P("Body", padlock.transform, kit.Box(new Vector3(0.16f, 0.13f, 0.06f), 0.02f), M("Padlock", new Color(0.85f, 0.7f, 0.25f), 0.3f, 0.5f), Vector3.zero);
            foreach (int k in new[] { -1, 1 })
                P("Shackle", padlock.transform, kit.Cyl(0.012f, 0.09f, 8), steel, new Vector3(k * 0.045f, 0.1f, 0));
            P("ShackleTop", padlock.transform, kit.Box(new Vector3(0.11f, 0.024f, 0.024f), 0.01f), steel, new Vector3(0, 0.145f, 0));
            P("Keyhole", padlock.transform, kit.Cyl(0.014f, 0.02f, 8), M("Dark", new Color(0.15f, 0.15f, 0.17f)), new Vector3(0, -0.01f, 0.031f), new Vector3(90, 0, 0));
            var sold = P("SoldTag", go.transform, kit.Box(new Vector3(0.36f, 0.12f, 0.02f), 0.01f), M("Sold", new Color(0.9f, 0.22f, 0.2f)), new Vector3(0, 0.12f, 0.1f), new Vector3(0, 0, -12));
            sold.SetActive(false);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0, 0.3f, 0.05f);
            bc.size = new Vector3(SlotWidth - 0.05f, 0.62f, 0.5f);
            go.AddComponent<OutlineHighlight>();
            var item = go.AddComponent<ShopShelfItem>();
            Wire.Set(item, ("boot", boot), ("hud", hud), ("sfx", sfx), ("confetti", Confetti), ("itemId", it.Id),
                ("model", model), ("padlock", padlock), ("soldTag", sold));
            return item;
        }

        private static Color TagColor(string businessId) => businessId switch
        {
            "lemonade" => new Color(1f, 0.85f, 0.15f),
            "tacos" => new Color(0.9f, 0.28f, 0.22f),
            "carwash" => new Color(0.25f, 0.55f, 0.9f),
            "cafe" => new Color(0.55f, 0.36f, 0.22f),
            "gym" => new Color(0.2f, 0.2f, 0.24f),
            "hotel" => new Color(0.85f, 0.68f, 0.25f),
            _ => new Color(0.55f, 0.4f, 0.75f),
        };

        /// <summary>Encoge un modelo para que quepa en la caja dada, apoyado en y = 0 y centrado.</summary>
        private static void FitInto(GameObject model, Vector3 box)
        {
            var b = Bounds(model);
            float s = Mathf.Min(box.x / Mathf.Max(0.01f, b.size.x), box.y / Mathf.Max(0.01f, b.size.y), box.z / Mathf.Max(0.01f, b.size.z));
            s = Mathf.Min(s, 1.5f);
            model.transform.localScale = Vector3.one * s;
            b = Bounds(model);
            var parent = model.transform.parent;
            var bottom = parent.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            model.transform.localPosition -= bottom;
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ------------------------------------------------------------------ artículos en el mundo

        /// <summary>
        /// Coloca cada artículo de negocio en su local (marcos con +z hacia la calle y el mostrador en z = 0) y la
        /// ropa en las manos. <paramref name="frames"/>: negocio → (posición, giro) del mostrador.
        /// </summary>
        public void Placements(Transform world, Dictionary<string, (Vector3 pos, Quaternion rot)> frames, Transform leftHand, Transform rightHand,
            Renderer[] mittens)
        {
            var root = BuildKit.Empty("ShopItems", world, Vector3.zero).transform;
            foreach (var it in shop.Items)
            {
                if (string.IsNullOrEmpty(it.BusinessId)) continue;
                if (!frames.TryGetValue(it.BusinessId, out var frame) || !Spots.TryGetValue(it.Id, out var spot)) continue;
                var anchor = BuildKit.Empty("Item_" + it.Id, root, Vector3.zero).transform;
                anchor.SetPositionAndRotation(frame.pos + frame.rot * spot.pos, frame.rot * Quaternion.Euler(0, spot.yaw, 0));
                var visual = Model(it.Id, anchor);
                AddView(anchor.gameObject, it.Id, visual, false);
            }

            // Ropa: en las manos, sin sombras.
            AddView(rightHand.gameObject, "gloves", null, true, mittens, new Color(0.55f, 0.33f, 0.18f));
            HandView(leftHand, "watch", h =>
            {
                P("Band", h, kit.Cyl(0.056f, 0.03f, 14), M("WatchBand", new Color(0.25f, 0.18f, 0.12f)), Vector3.zero, new Vector3(90, 0, 0));
                P("Case", h, kit.Cyl(0.024f, 0.014f, 14), M("Gold", new Color(0.95f, 0.75f, 0.25f), 0.4f, 0.7f), new Vector3(0, 0.056f, 0));
                P("Dial", h, kit.Cyl(0.019f, 0.016f, 14), white, new Vector3(0, 0.057f, 0));
            }, new Vector3(0, -0.01f, -0.125f));
            HandView(rightHand, "rings", h =>
            {
                var gold = M("Gold", new Color(0.95f, 0.75f, 0.25f), 0.4f, 0.7f);
                P("Ring1", h, kit.Ball(0.016f, new Vector3(1.2f, 0.6f, 1.2f)), gold, new Vector3(0.02f, 0, 0.0f));
                P("Ring2", h, kit.Ball(0.016f, new Vector3(1.2f, 0.6f, 1.2f)), gold, new Vector3(-0.015f, 0, 0.012f));
                P("Gem", h, kit.Ball(0.009f), M("Gem", new Color(0.3f, 0.8f, 0.95f), 0.5f, 0.8f), new Vector3(0.02f, 0.008f, 0.0f));
            }, new Vector3(0, 0.045f, 0.035f));
            foreach (var hand in new[] { leftHand, rightHand })
                HandView(hand, "suit_sleeve", h =>
                {
                    P("Sleeve", h, kit.Cyl(0.062f, 0.16f, 14), M("Suit", new Color(0.16f, 0.18f, 0.28f), 0.15f, 0.1f), Vector3.zero, new Vector3(90, 0, 0));
                    P("Button", h, kit.Cyl(0.009f, 0.01f, 8), M("Gold", new Color(0.95f, 0.75f, 0.25f), 0.4f, 0.7f), new Vector3(0.05f, 0.03f, 0.04f), new Vector3(0, 0, 90));
                }, new Vector3(0, -0.012f, -0.2f));
        }

        private Material white => M("White", new Color(0.99f, 0.98f, 0.95f), 0.1f, 0.05f);

        private void HandView(Transform hand, string id, System.Action<Transform> build, Vector3 at)
        {
            var host = BuildKit.Empty("Outfit_" + id, hand, at);
            var visual = BuildKit.Empty("Visual", host.transform, Vector3.zero);
            build(visual.transform);
            foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            AddView(host, id, visual, true);
        }

        private void AddView(GameObject host, string id, GameObject visual, bool immediate, Renderer[] tint = null, Color tintColor = default)
        {
            var view = host.AddComponent<ShopItemView>();
            Wire.Set(view, ("boot", boot), ("itemId", id), ("visual", visual), ("confetti", Confetti), ("sfx", sfx), ("immediate", immediate),
                ("tintRenderers", tint ?? new Renderer[0]), ("tint", tintColor));
            Views.Add(view);
        }

        /// <summary>Sitio de cada artículo de negocio en el marco de su mostrador (x a la derecha mirando a la calle).</summary>
        private static readonly Dictionary<string, (Vector3 pos, float yaw)> Spots = new Dictionary<string, (Vector3, float)>
        {
            // Puesto de limonada (mostrador de 2,2 m).
            ["lemon_parasol"] = (new Vector3(2.2f, 0, 0.9f), 0),
            ["lemon_sign"] = (new Vector3(-1.65f, 0, 0.1f), 15),
            ["lemon_cooler"] = (new Vector3(1.6f, 0, -0.4f), 0),
            ["lemon_press"] = (new Vector3(0.75f, 1.06f, -0.22f), 0),
            ["lemon_ice"] = (new Vector3(-0.8f, 1.06f, -0.22f), 0),
            // Locales 2-6 (mostrador de 3,2 m, paredes en x = ±3,6, mueble bajo a la izquierda).
            ["tacos_lights"] = (new Vector3(0, 2.72f, 0.97f), 0),
            ["tacos_salsa"] = (new Vector3(-2.55f, 1.0f, 0), 0),
            ["tacos_griddle"] = (new Vector3(0.9f, 1.06f, -0.15f), 0),
            ["carwash_flags"] = (new Vector3(4.6f, 0, 1.0f), 0),
            ["carwash_wax"] = (new Vector3(-2.55f, 1.0f, 0), 0),
            ["carwash_hose"] = (new Vector3(4.4f, 0, -1.3f), 0),
            ["cafe_plants"] = (new Vector3(4.4f, 0, 0.9f), 0),
            ["cafe_vinyl"] = (new Vector3(-2.55f, 1.0f, 0), 0),
            ["cafe_jug"] = (new Vector3(0.9f, 1.06f, -0.15f), 0),
            ["gym_mirrors"] = (new Vector3(4.4f, 0, 0.6f), -20),
            ["gym_neon"] = (new Vector3(0, 2.55f, 0.97f), 0),
            ["gym_clipboard"] = (new Vector3(0.9f, 1.06f, -0.15f), 0),
            ["hotel_lobby"] = (new Vector3(4.4f, 0, 0.9f), 0),
            ["hotel_mints"] = (new Vector3(-2.55f, 1.0f, 0), 0),
            ["hotel_cart"] = (new Vector3(4.4f, 0, -1.3f), -30),
        };

        // ------------------------------------------------------------------ formas

        /// <summary>Un artículo a su tamaño real, con la base en y = 0 y el frente hacia +z.</summary>
        public GameObject Model(string id, Transform parent)
        {
            var g = BuildKit.Empty("Model_" + id, parent, Vector3.zero);
            var t = g.transform;
            var gold = M("Gold", new Color(0.95f, 0.75f, 0.25f), 0.4f, 0.7f);
            var steel = M("Steel", new Color(0.6f, 0.62f, 0.66f), 0.3f, 0.5f);
            var dark = M("Dark", new Color(0.15f, 0.15f, 0.17f));
            var wood = M("Wood", new Color(0.72f, 0.5f, 0.3f), 0.1f, 0.05f);
            var lemon = M("Lemon", new Color(1f, 0.9f, 0.2f), 0.35f, 0.3f);
            var leaf = M("Leaf", new Color(0.35f, 0.7f, 0.3f), 0.2f, 0.1f);
            var red = M("Red", new Color(0.9f, 0.22f, 0.2f));
            switch (id)
            {
                case "gloves":
                    foreach (int k in new[] { -1, 1 })
                    {
                        P("Glove", t, kit.Ball(0.07f, new Vector3(1, 0.7f, 1.4f)), M("Leather", new Color(0.55f, 0.33f, 0.18f)), new Vector3(k * 0.09f, 0.05f, 0));
                        P("Thumb", t, kit.Ball(0.03f, new Vector3(1, 1, 1.4f)), M("Leather", new Color(0.55f, 0.33f, 0.18f)), new Vector3(k * 0.15f, 0.05f, 0.02f));
                    }
                    break;
                case "watch":
                    P("Band", t, kit.Cyl(0.06f, 0.035f, 16), M("WatchBand", new Color(0.25f, 0.18f, 0.12f)), new Vector3(0, 0.06f, 0), new Vector3(90, 0, 0));
                    P("Case", t, kit.Cyl(0.035f, 0.02f, 16), gold, new Vector3(0, 0.06f, 0.07f), new Vector3(90, 0, 0));
                    P("Dial", t, kit.Cyl(0.028f, 0.022f, 16), white, new Vector3(0, 0.06f, 0.072f), new Vector3(90, 0, 0));
                    break;
                case "rings":
                    for (int i = 0; i < 3; i++)
                        P("Ring", t, kit.Cyl(0.025f, 0.012f, 14), gold, new Vector3(-0.06f + i * 0.06f, 0.01f + (i == 1 ? 0.02f : 0), 0), new Vector3(70, 0, 0));
                    P("Cushion", t, kit.Box(new Vector3(0.22f, 0.03f, 0.12f), 0.015f), red, new Vector3(0, -0.01f, 0));
                    break;
                case "suit_sleeve":
                    P("Sleeve", t, kit.Cyl(0.07f, 0.35f, 16), M("Suit", new Color(0.16f, 0.18f, 0.28f), 0.15f, 0.1f), new Vector3(0, 0.07f, 0), new Vector3(90, 0, 0));
                    P("Cuff", t, kit.Cyl(0.062f, 0.04f, 16), white, new Vector3(0, 0.07f, 0.19f), new Vector3(90, 0, 0));
                    P("Cufflink", t, kit.Cyl(0.012f, 0.01f, 8), gold, new Vector3(0.062f, 0.07f, 0.19f), new Vector3(0, 0, 90));
                    break;
                case "lemon_parasol":
                    P("Pole", t, kit.Cyl(0.03f, 2.3f, 8), white, new Vector3(0, 1.15f, 0));
                    P("Base", t, kit.Cyl(0.25f, 0.08f, 14), dark, new Vector3(0, 0.04f, 0));
                    P("CanopyY", t, kit.Cyl(1.2f, 0.45f, 12, 0.02f), lemon, new Vector3(0, 2.2f, 0));
                    P("CanopyW", t, kit.Cyl(0.6f, 0.22f, 12, 0.02f), white, new Vector3(0, 2.44f, 0));
                    P("Tip", t, kit.Ball(0.06f), lemon, new Vector3(0, 2.62f, 0));
                    break;
                case "lemon_sign":
                    // Pizarra de caballete con un limón pintado.
                    P("BoardF", t, kit.Box(new Vector3(0.6f, 0.9f, 0.04f), 0.02f), dark, new Vector3(0, 0.5f, 0.12f), new Vector3(-10, 0, 0));
                    P("BoardB", t, kit.Box(new Vector3(0.6f, 0.9f, 0.04f), 0.02f), wood, new Vector3(0, 0.5f, -0.12f), new Vector3(10, 0, 0));
                    P("Frame", t, kit.Box(new Vector3(0.66f, 0.06f, 0.06f), 0.01f), wood, new Vector3(0, 0.96f, 0));
                    P("Lemon", t, kit.Ball(0.13f, new Vector3(1.3f, 1, 0.3f)), lemon, new Vector3(0, 0.6f, 0.17f), new Vector3(-10, 0, 0));
                    P("Line", t, kit.Box(new Vector3(0.4f, 0.04f, 0.01f), 0.005f), white, new Vector3(0, 0.33f, 0.15f), new Vector3(-10, 0, 0));
                    break;
                case "lemon_cooler":
                    P("Box", t, kit.Box(new Vector3(0.7f, 0.45f, 0.45f), 0.05f), M("CoolerBlue", new Color(0.25f, 0.6f, 0.95f)), new Vector3(0, 0.23f, 0));
                    P("Lid", t, kit.Box(new Vector3(0.74f, 0.08f, 0.49f), 0.03f), white, new Vector3(0, 0.49f, 0));
                    P("Handle", t, kit.Box(new Vector3(0.35f, 0.04f, 0.06f), 0.015f), white, new Vector3(0, 0.56f, 0));
                    P("Lemon", t, kit.Ball(0.07f, new Vector3(1.3f, 1, 0.3f)), lemon, new Vector3(0, 0.25f, 0.23f));
                    break;
                case "lemon_press":
                    P("Base", t, kit.Box(new Vector3(0.24f, 0.04f, 0.2f), 0.01f), steel, new Vector3(0, 0.02f, 0));
                    P("Column", t, kit.Cyl(0.018f, 0.32f, 8), steel, new Vector3(0, 0.18f, -0.07f));
                    P("Cup", t, kit.Cyl(0.06f, 0.06f, 12, 0.075f), steel, new Vector3(0, 0.07f, 0.02f));
                    P("Lever", t, kit.Box(new Vector3(0.04f, 0.03f, 0.3f), 0.01f), red, new Vector3(0, 0.33f, 0.05f), new Vector3(-20, 0, 0));
                    P("Knob", t, kit.Ball(0.03f), red, new Vector3(0, 0.38f, 0.19f));
                    P("Lemon", t, kit.Ball(0.04f, new Vector3(1.3f, 1, 1)), lemon, new Vector3(0.09f, 0.06f, 0.05f));
                    break;
                case "lemon_ice":
                    P("Bucket", t, kit.Cyl(0.1f, 0.18f, 14, 0.12f), steel, new Vector3(0, 0.09f, 0));
                    for (int i = 0; i < 5; i++)
                        P("Ice", t, kit.Box(new Vector3(0.05f, 0.05f, 0.05f), 0.012f), M("Ice", new Color(0.8f, 0.95f, 1f), 0.5f, 0.6f),
                            new Vector3(-0.05f + (i % 3) * 0.05f, 0.19f + (i / 3) * 0.03f, -0.02f + (i % 2) * 0.04f), new Vector3(i * 17, i * 31, 0));
                    break;
                case "tacos_lights":
                {
                    var bulbs = new[] { red, lemon, leaf, M("BulbBlue", new Color(0.3f, 0.6f, 0.95f), 0.5f, 0.4f) };
                    P("Wire", t, kit.Box(new Vector3(7.2f, 0.015f, 0.015f), 0.005f), dark, new Vector3(0, 0.08f, 0));
                    for (int i = 0; i < 15; i++)
                    {
                        float x = -3.5f + i * 0.5f;
                        float sag = Mathf.Sin(Mathf.Repeat(x + 3.5f, 2.5f) / 2.5f * Mathf.PI) * 0.12f;
                        P("Bulb", t, kit.Ball(0.06f, new Vector3(1, 1.3f, 1)), bulbs[i % bulbs.Length], new Vector3(x, 0.05f - sag, 0));
                    }
                    break;
                }
                case "tacos_salsa":
                {
                    var sauces = new[] { red, leaf, M("Mustard", new Color(0.95f, 0.75f, 0.2f)) };
                    for (int i = 0; i < 3; i++)
                    {
                        P("Bottle", t, kit.Cyl(0.05f, 0.22f, 12), sauces[i], new Vector3(-0.13f + i * 0.13f, 0.11f, 0));
                        P("Cap", t, kit.Cyl(0.02f, 0.06f, 8, 0.005f), white, new Vector3(-0.13f + i * 0.13f, 0.25f, 0));
                    }
                    P("Tray", t, kit.Box(new Vector3(0.42f, 0.03f, 0.16f), 0.01f), wood, new Vector3(0, 0.0f, 0));
                    break;
                }
                case "tacos_griddle":
                    P("Plate", t, kit.Box(new Vector3(0.6f, 0.06f, 0.36f), 0.02f), dark, new Vector3(0, 0.03f, 0));
                    for (int k = -1; k <= 1; k += 2)
                        P("Tortilla", t, kit.Cyl(0.1f, 0.012f, 14), M("Tortilla", new Color(0.96f, 0.86f, 0.6f)), new Vector3(k * 0.14f, 0.07f, 0));
                    P("Spatula", t, kit.Box(new Vector3(0.05f, 0.01f, 0.28f), 0.004f), steel, new Vector3(0, 0.075f, 0.05f), new Vector3(0, 30, 0));
                    break;
                case "carwash_flags":
                    P("Pole", t, kit.Cyl(0.03f, 2.8f, 8), white, new Vector3(0, 1.4f, 0));
                    P("Base", t, kit.Cyl(0.22f, 0.1f, 12), dark, new Vector3(0, 0.05f, 0));
                    for (int i = 0; i < 4; i++)
                        P("Flag", t, kit.Box(new Vector3(0.02f, 0.3f, 0.5f), 0.005f), i % 2 == 0 ? M("FlagBlue", new Color(0.25f, 0.55f, 0.9f)) : white,
                            new Vector3(0, 2.6f - i * 0.36f, 0.27f));
                    break;
                case "carwash_wax":
                    P("Can", t, kit.Cyl(0.09f, 0.22f, 14), M("Wax", new Color(0.25f, 0.55f, 0.9f)), new Vector3(0, 0.11f, 0));
                    P("Label", t, kit.Cyl(0.092f, 0.08f, 14), white, new Vector3(0, 0.12f, 0));
                    P("Lid", t, kit.Cyl(0.095f, 0.03f, 14), steel, new Vector3(0, 0.235f, 0));
                    P("Sponge", t, kit.Box(new Vector3(0.14f, 0.06f, 0.09f), 0.02f), lemon, new Vector3(0.17f, 0.03f, 0.02f), new Vector3(0, 20, 0));
                    break;
                case "carwash_hose":
                    P("Reel", t, kit.Cyl(0.35f, 0.25f, 18), M("HoseGreen", new Color(0.3f, 0.7f, 0.35f)), new Vector3(0, 0.4f, 0), new Vector3(0, 0, 90));
                    P("Hub", t, kit.Cyl(0.12f, 0.3f, 12), steel, new Vector3(0, 0.4f, 0), new Vector3(0, 0, 90));
                    P("Stand", t, kit.Box(new Vector3(0.5f, 0.06f, 0.4f), 0.02f), dark, new Vector3(0, 0.03f, 0));
                    P("Nozzle", t, kit.Cyl(0.03f, 0.25f, 8), M("NozzleYellow", new Color(1f, 0.8f, 0.1f)), new Vector3(0.25f, 0.2f, 0.25f), new Vector3(60, 0, 0));
                    break;
                case "cafe_plants":
                    P("Pot", t, kit.Cyl(0.22f, 0.4f, 14, 0.28f), M("Terracotta", new Color(0.8f, 0.45f, 0.3f)), new Vector3(0, 0.2f, 0));
                    P("Leaves", t, kit.Ball(0.38f, new Vector3(1, 1.3f, 1)), leaf, new Vector3(0, 0.8f, 0));
                    P("Leaves2", t, kit.Ball(0.25f), M("Leaf2", new Color(0.25f, 0.55f, 0.25f)), new Vector3(0.15f, 1.15f, 0.05f));
                    break;
                case "cafe_vinyl":
                    P("Box", t, kit.Box(new Vector3(0.4f, 0.12f, 0.32f), 0.02f), wood, new Vector3(0, 0.06f, 0));
                    P("Disc", t, kit.Cyl(0.13f, 0.01f, 20), dark, new Vector3(-0.03f, 0.125f, 0));
                    P("Label", t, kit.Cyl(0.04f, 0.012f, 12), red, new Vector3(-0.03f, 0.126f, 0));
                    P("Arm", t, kit.Box(new Vector3(0.02f, 0.015f, 0.18f), 0.005f), steel, new Vector3(0.14f, 0.14f, 0.0f), new Vector3(0, -25, 0));
                    break;
                case "cafe_jug":
                    P("Jug", t, kit.Cyl(0.07f, 0.16f, 14, 0.055f), steel, new Vector3(0, 0.08f, 0));
                    P("Spout", t, kit.Cyl(0.015f, 0.05f, 8, 0.008f), steel, new Vector3(0, 0.15f, 0.07f), new Vector3(50, 0, 0));
                    P("Handle", t, kit.Box(new Vector3(0.02f, 0.1f, 0.04f), 0.01f), steel, new Vector3(0, 0.09f, -0.09f));
                    P("Foam", t, kit.Ball(0.055f, new Vector3(1, 0.3f, 1)), white, new Vector3(0, 0.16f, 0));
                    break;
                case "gym_mirrors":
                    P("Frame", t, kit.Box(new Vector3(0.9f, 1.9f, 0.08f), 0.03f), M("GymRed", new Color(0.92f, 0.22f, 0.2f)), new Vector3(0, 1.0f, 0));
                    P("Glass", t, kit.Box(new Vector3(0.78f, 1.75f, 0.02f), 0.005f), M("Mirror", new Color(0.75f, 0.88f, 0.95f), 0.6f, 0.9f), new Vector3(0, 1.0f, 0.045f));
                    foreach (int k in new[] { -1, 1 })
                        P("Foot", t, kit.Box(new Vector3(0.1f, 0.05f, 0.4f), 0.01f), dark, new Vector3(k * 0.35f, 0.025f, 0));
                    break;
                case "gym_neon":
                    P("Back", t, kit.Box(new Vector3(3.0f, 0.4f, 0.05f), 0.02f), dark, new Vector3(0, 0.2f, 0));
                    for (int i = 0; i < 6; i++)
                        P("Tube", t, kit.Cyl(0.025f, 0.32f, 8), M("Neon", new Color(1f, 0.3f, 0.75f), 0.6f, 0.4f), new Vector3(-1.25f + i * 0.5f, 0.2f, 0.05f), new Vector3(0, 0, i % 2 == 0 ? 20 : -20));
                    break;
                case "gym_clipboard":
                    P("Board", t, kit.Box(new Vector3(0.24f, 0.33f, 0.015f), 0.005f), wood, new Vector3(0, 0.17f, 0), new Vector3(-15, 0, 0));
                    P("Paper", t, kit.Box(new Vector3(0.2f, 0.26f, 0.005f), 0.002f), white, new Vector3(0, 0.15f, 0.012f), new Vector3(-15, 0, 0));
                    P("Clip", t, kit.Box(new Vector3(0.09f, 0.03f, 0.03f), 0.008f), steel, new Vector3(0, 0.32f, 0.04f), new Vector3(-15, 0, 0));
                    break;
                case "hotel_lobby":
                    P("Pot", t, kit.Cyl(0.25f, 0.5f, 14, 0.3f), gold, new Vector3(0, 0.25f, 0));
                    P("Trunk", t, kit.Cyl(0.04f, 0.9f, 8), wood, new Vector3(0, 0.9f, 0));
                    P("Crown", t, kit.Ball(0.45f, new Vector3(1, 0.8f, 1)), leaf, new Vector3(0, 1.5f, 0));
                    break;
                case "hotel_mints":
                    P("Bowl", t, kit.Cyl(0.14f, 0.07f, 16, 0.18f), gold, new Vector3(0, 0.035f, 0));
                    for (int i = 0; i < 6; i++)
                        P("Mint", t, kit.Box(new Vector3(0.05f, 0.015f, 0.05f), 0.006f), i % 2 == 0 ? M("MintGreen", new Color(0.5f, 0.9f, 0.7f)) : white,
                            new Vector3(Mathf.Cos(i) * 0.07f, 0.08f, Mathf.Sin(i) * 0.07f), new Vector3(0, i * 40, 0));
                    break;
                case "hotel_cart":
                    P("Base", t, kit.Box(new Vector3(0.9f, 0.08f, 0.5f), 0.02f), gold, new Vector3(0, 0.2f, 0));
                    P("Shelf", t, kit.Box(new Vector3(0.9f, 0.06f, 0.5f), 0.02f), gold, new Vector3(0, 0.9f, 0));
                    foreach (int k in new[] { -1, 1 })
                        P("Bar", t, kit.Cyl(0.02f, 0.75f, 8), gold, new Vector3(k * 0.42f, 0.55f, 0));
                    foreach (int kx in new[] { -1, 1 })
                        foreach (int kz in new[] { -1, 1 })
                            P("Wheel", t, kit.Cyl(0.08f, 0.04f, 10), dark, new Vector3(kx * 0.38f, 0.08f, kz * 0.2f), new Vector3(0, 0, 90));
                    for (int i = 0; i < 3; i++)
                        P("Towel", t, kit.Box(new Vector3(0.25f, 0.08f, 0.35f), 0.03f), white, new Vector3(-0.28f + i * 0.28f, 0.98f, 0));
                    break;
                default:
                    P("Box", t, kit.Box(new Vector3(0.3f, 0.3f, 0.3f), 0.04f), red, new Vector3(0, 0.15f, 0));
                    break;
            }
            return g;
        }
    }
}
