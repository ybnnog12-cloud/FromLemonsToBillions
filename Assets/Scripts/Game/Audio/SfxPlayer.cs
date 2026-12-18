using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lemons.Game.Audio
{
    public enum Sfx { Squeeze, Stir, Pour, Serve, Cash, CashBig, Upgrade, Click, Error }

    /// <summary>
    /// Efectos de sonido sintetizados por código (§17.1), con variación de tono ±5 %,
    /// y galimatías para las voces (§17.2). No hay archivos de audio de terceros.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        private const int Rate = 44100;
        [SerializeField] private float volume = 0.7f;
        private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        private AudioClip[] syllables;
        private AudioSource source, voice;
        private float sfxScale = 1f, voiceScale = 1f;

        /// <summary>Volúmenes de los ajustes (0-1): efectos y voces. El general va en el AudioListener.</summary>
        public void SetVolumes(float sfxVolume, float voiceVolume)
        {
            sfxScale = Mathf.Clamp01(sfxVolume);
            voiceScale = Mathf.Clamp01(voiceVolume);
        }
        private System.Random rng = new System.Random(1234);

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0;

            clips[Sfx.Squeeze] = Make("squeeze", 0.35f, (t, r) => Noise(r) * Env(t, 0.01f, 0.35f) * 0.5f * (0.6f + 0.4f * Mathf.Sin(t * 60)));
            clips[Sfx.Stir] = Make("stir", 0.09f, (t, r) => Mathf.Sin(t * 2 * Mathf.PI * 2600) * Env(t, 0.002f, 0.09f) * 0.35f);
            clips[Sfx.Pour] = Make("pour", 0.5f, (t, r) => Noise(r) * Env(t, 0.05f, 0.5f) * 0.25f * (0.5f + 0.5f * Mathf.Sin(t * 30)));
            clips[Sfx.Serve] = Make("serve", 0.18f, (t, r) => Mathf.Sin(t * 2 * Mathf.PI * Mathf.Lerp(500, 900, t / 0.18f)) * Env(t, 0.005f, 0.18f) * 0.5f);
            clips[Sfx.Cash] = Make("cash", 0.45f, (t, r) => Bell(t, 1568) * Env(t, 0.002f, 0.45f) + Bell(t - 0.06f, 2093) * Env(t - 0.06f, 0.002f, 0.38f));
            clips[Sfx.CashBig] = Make("cashbig", 0.8f, (t, r) =>
                Bell(t, 1319) * Env(t, 0.002f, 0.6f) + Bell(t - 0.08f, 1568) * Env(t - 0.08f, 0.002f, 0.6f) + Bell(t - 0.16f, 2093) * Env(t - 0.16f, 0.002f, 0.6f));
            clips[Sfx.Upgrade] = Make("upgrade", 0.6f, (t, r) =>
            {
                float[] notes = { 523, 659, 784, 1047 };
                int i = Mathf.Min(3, (int)(t / 0.12f));
                float local = t - i * 0.12f;
                return Square(t, notes[i]) * 0.18f * Env(local, 0.005f, i == 3 ? 0.24f : 0.12f);
            });
            clips[Sfx.Click] = Make("click", 0.05f, (t, r) => Mathf.Sin(t * 2 * Mathf.PI * 1200) * Env(t, 0.001f, 0.05f) * 0.4f);
            clips[Sfx.Error] = Make("error", 0.25f, (t, r) => Square(t, 180) * Env(t, 0.005f, 0.25f) * 0.18f);

            // Galimatías: sílabas cortas con dos formantes, para que "hablen" en cualquier idioma.
            syllables = new AudioClip[6];
            for (int s = 0; s < syllables.Length; s++)
            {
                float f1 = 300 + 120 * s, f2 = 900 + 260 * ((s * 3) % 6);
                syllables[s] = Make("syl" + s, 0.11f, (t, r) =>
                    (Mathf.Sin(t * 2 * Mathf.PI * f1) * 0.6f + Mathf.Sin(t * 2 * Mathf.PI * f2) * 0.25f) * Square(t, 140) * Env(t, 0.01f, 0.11f) * 0.45f);
            }
        }

        public void Play(Sfx sfx, float volumeScale = 1f)
        {
            if (!clips.TryGetValue(sfx, out var clip)) return;
            source.pitch = 1f + ((float)rng.NextDouble() - 0.5f) * 0.1f;
            source.PlayOneShot(clip, volume * volumeScale * sfxScale);
        }

        /// <summary>Habla en galimatías: una sílaba por cada pocas letras del texto, con el tono del personaje.</summary>
        public void Speak(string text, float pitch)
        {
            if (string.IsNullOrEmpty(text)) return;
            StopAllCoroutines();
            StartCoroutine(SpeakRoutine(Mathf.Clamp(text.Length / 5, 2, 14), pitch));
        }

        private System.Collections.IEnumerator SpeakRoutine(int count, float pitch)
        {
            for (int i = 0; i < count; i++)
            {
                voice.pitch = pitch * (0.92f + (float)rng.NextDouble() * 0.16f);
                voice.PlayOneShot(syllables[rng.Next(syllables.Length)], volume * 0.8f * voiceScale);
                yield return new WaitForSecondsRealtime(0.09f + (float)rng.NextDouble() * 0.05f);
            }
        }

        private AudioClip Make(string name, float seconds, Func<float, System.Random, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var r = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate, r), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);
        private static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * f));
        private static float Bell(float t, float f) => t < 0 ? 0 : (Mathf.Sin(t * 2 * Mathf.PI * f) + 0.4f * Mathf.Sin(t * 2 * Mathf.PI * f * 2.76f)) * 0.3f;

        /// <summary>Envolvente: ataque lineal y caída exponencial hasta el final.</summary>
        private static float Env(float t, float attack, float length)
        {
            if (t < 0 || t > length) return 0;
            if (t < attack) return t / attack;
            float k = (t - attack) / Mathf.Max(1e-4f, length - attack);
            return Mathf.Pow(1 - k, 2.5f);
        }
    }
}
