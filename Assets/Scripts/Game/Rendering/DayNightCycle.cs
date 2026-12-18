using Lemons.Core.Economy;
using UnityEngine;

namespace Lemons.Game.Rendering
{
    /// <summary>
    /// Día, noche y clima (§5.4): el sol sigue la hora de la simulación (amanece a las 6:00), de noche se encienden
    /// ventanas y farolas, y el clima del día cambia la luz, la niebla y la lluvia. Solo lee la simulación.
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private Light sun;
        [SerializeField] private ParticleSystem rain;
        [SerializeField] private Transform follow;
        [SerializeField] private float dayIntensity = 1.25f;
        [SerializeField] private float nightIntensity = 0.28f;
        [SerializeField] private Color nightSun = new Color(0.55f, 0.62f, 0.95f);
        [SerializeField] private Color duskSun = new Color(1f, 0.6f, 0.38f);
        [SerializeField] private Color nightAmbient = new Color(0.16f, 0.18f, 0.32f);
        [SerializeField] private Color nightFog = new Color(0.1f, 0.12f, 0.22f);
        [SerializeField] private Color rainFog = new Color(0.55f, 0.6f, 0.66f);
        [SerializeField] private float sunYaw = -35f;

        private static readonly int NightId = Shader.PropertyToID("_LemonsNight");
        private static readonly int WindId = Shader.PropertyToID("_LemonsWind");
        private Material sky;
        private float skyExposure = 1.2f, fogStart, fogEnd, weatherBlend, heatBlend;
        private Color skyTint, daySun, dayAmbientSky, dayAmbientEquator, dayAmbientGround, dayFog;

        /// <summary>0 de día, 1 de noche cerrada.</summary>
        public float Night { get; private set; }
        public double Hour { get; private set; }

        private void Awake()
        {
            // Copia del cielo para no tocar el material del proyecto al cambiarlo en juego.
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
                if (sky.HasProperty("_Exposure")) skyExposure = sky.GetFloat("_Exposure");
                if (sky.HasProperty("_SkyTint")) skyTint = sky.GetColor("_SkyTint");
            }
            // Los colores de día son los que dejó el builder en la escena (paleta de la ciudad).
            daySun = sun.color;
            dayAmbientSky = RenderSettings.ambientSkyColor;
            dayAmbientEquator = RenderSettings.ambientEquatorColor;
            dayAmbientGround = RenderSettings.ambientGroundColor;
            dayFog = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(NightId, 0);
            Shader.SetGlobalFloat(WindId, 0);
            if (sky != null) Destroy(sky);
        }

        private void Update()
        {
            var ctx = boot.Ctx;
            Hour = EconomyModel.HourOfDay(ctx.Data.Economy, ctx.Sim.State.Time);
            float h = (float)Hour;
            // Noche: de 21:00 a 5:00 del todo; transiciones de una hora y media.
            Night = 1f - Mathf.Clamp01(Mathf.Min(Mathf.InverseLerp(5f, 6.5f, h), Mathf.InverseLerp(21.5f, 20f, h)));
            if (h < 5f || h > 21.5f) Night = 1f;

            string weather = ctx.Sim.State.WeatherId;
            float wetTarget = weather == "rain" ? 1f : weather == "cloudy" ? 0.5f : weather == "after_rain" ? 0.2f : 0f;
            weatherBlend = Mathf.MoveTowards(weatherBlend, wetTarget, Time.deltaTime * 0.3f);
            heatBlend = Mathf.MoveTowards(heatBlend, weather == "heatwave" ? 1f : 0f, Time.deltaTime * 0.3f);

            // Sol: sube de 6:00 a 13:30 y baja hasta las 21:00. De noche, luz de luna fija.
            float dayT = Mathf.InverseLerp(6f, 21f, h);
            float elevation = Mathf.Sin(dayT * Mathf.PI) * 62f;
            if (Night >= 1f) elevation = 40f;
            sun.transform.rotation = Quaternion.Euler(Mathf.Max(6f, elevation), sunYaw + dayT * 120f, 0);
            float low = 1f - Mathf.Clamp01(elevation / 25f);
            Color dayColor = Color.Lerp(daySun, duskSun, low * 0.8f);
            dayColor = Color.Lerp(dayColor, new Color(1f, 0.88f, 0.7f), heatBlend * 0.5f);
            sun.color = Color.Lerp(dayColor, nightSun, Night);
            sun.intensity = Mathf.Lerp(dayIntensity * (1f - 0.45f * weatherBlend), nightIntensity, Night);
            sun.shadowStrength = Mathf.Lerp(0.85f, 0.4f, Mathf.Max(Night, weatherBlend));

            var grey = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientSkyColor = Color.Lerp(Color.Lerp(dayAmbientSky, grey, weatherBlend * 0.5f), nightAmbient, Night);
            RenderSettings.ambientEquatorColor = Color.Lerp(dayAmbientEquator, nightAmbient * 0.8f, Night);
            RenderSettings.ambientGroundColor = Color.Lerp(dayAmbientGround, nightAmbient * 0.5f, Night);
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(dayFog, rainFog, weatherBlend), nightFog, Night);
            RenderSettings.fogStartDistance = Mathf.Lerp(fogStart, fogStart * 0.5f, weatherBlend);
            RenderSettings.fogEndDistance = Mathf.Lerp(fogEnd, fogEnd * 0.6f, weatherBlend);
            if (sky != null)
            {
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", Mathf.Lerp(skyExposure * (1f - 0.35f * weatherBlend), 0.12f, Night));
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", Color.Lerp(skyTint, grey, weatherBlend * 0.7f));
            }
            Shader.SetGlobalFloat(NightId, Night);
            // Viento: brisa suave que sopla más fuerte con lluvia.
            Shader.SetGlobalFloat(WindId, Mathf.Lerp(0.07f, 0.2f, weatherBlend));

            if (rain != null)
            {
                if (follow != null) rain.transform.position = follow.position + Vector3.up * 12f;
                bool raining = weather == "rain";
                if (raining && !rain.isEmitting) rain.Play();
                else if (!raining && rain.isEmitting) rain.Stop();
            }
        }
    }
}
