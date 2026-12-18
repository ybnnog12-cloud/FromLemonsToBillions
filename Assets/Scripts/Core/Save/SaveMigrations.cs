using Newtonsoft.Json.Linq;

namespace Lemons.Core.Save
{
    /// <summary>
    /// Migraciones de guardado por versión (§20.3). Cada paso lleva el JSON de la versión N a la N+1.
    /// La versión 1 (M2-M4.5) era el GameState sin sobre: se envuelve antes de migrar.
    /// </summary>
    public static class SaveMigrations
    {
        /// <summary>Versión del archivo tal como venía, antes de migrar (0 si no se reconoce).</summary>
        public static int DetectVersion(JObject root)
        {
            if (root == null) return 0;
            if (root["State"] is JObject) return root.Value<int?>("Version") ?? 0;
            // Sin sobre: un GameState suelto de la versión 1.
            return root["Money"] != null ? 1 : 0;
        }

        /// <summary>Lleva el JSON a <see cref="GameInfo.SaveVersion"/>. Devuelve null si la versión no se puede migrar.</summary>
        public static JObject Migrate(JObject root)
        {
            int version = DetectVersion(root);
            if (version < 1 || version > GameInfo.SaveVersion) return null;
            if (version == 1 && !(root["State"] is JObject)) root = Wrap(root);
            while (version < GameInfo.SaveVersion)
            {
                switch (version)
                {
                    case 1: V1ToV2(root); break;
                    case 2: V2ToV3(root); break;
                    default: return null;
                }
                version++;
                root["Version"] = version;
                ((JObject)root["State"])["Version"] = version;
            }
            return root;
        }

        private static JObject Wrap(JObject bare) => new JObject
        {
            ["Version"] = 1,
            ["SavedAtUnix"] = 0L,
            ["PlaySeconds"] = 0.0,
            ["State"] = bare,
            ["Checksum"] = null,
        };

        /// <summary>1 → 2: listas añadidas en M4/M4.5 y campos del sobre.</summary>
        private static void V1ToV2(JObject root)
        {
            var state = (JObject)root["State"];
            foreach (var list in new[] { "Districts", "Vehicles", "OwnedItems" })
                if (!(state[list] is JArray)) state[list] = new JArray();
            if (!(state["Businesses"] is JObject)) state["Businesses"] = new JObject();
            if (root["SavedAtUnix"] == null || root["SavedAtUnix"].Type == JTokenType.Null) root["SavedAtUnix"] = 0L;
            if (root["PlaySeconds"] == null || root["PlaySeconds"].Type == JTokenType.Null) root["PlaySeconds"] = 0.0;
        }

        /// <summary>2 → 3: colecciones y estado de eventos, periódico y rival añadidos en M6.</summary>
        private static void V2ToV3(JObject root)
        {
            var state = (JObject)root["State"];
            if (!(state["Plots"] is JObject)) state["Plots"] = new JObject();
            foreach (var list in new[] { "Flags", "ShownEvents", "Modifiers", "Headlines" })
                if (!(state[list] is JArray)) state[list] = new JArray();
            if (state["PhoneUnlocked"] == null) state["PhoneUnlocked"] = false;
            if (state["RivalArrived"] == null) state["RivalArrived"] = false;
            if (state["LastNewspaperDay"] == null) state["LastNewspaperDay"] = 0;
            if (state["NextEventAt"] == null) state["NextEventAt"] = 0.0;
            if (state["NextSabotageAt"] == null) state["NextSabotageAt"] = 0.0;
            if (state["NextRivalPlotAt"] == null) state["NextRivalPlotAt"] = 0.0;
            if (state["RivalBuyouts"] == null) state["RivalBuyouts"] = 0;
        }
    }
}
