using Lemons.Game.Npc;
using UnityEngine;

namespace Lemons.Game.City
{
    /// <summary>Un peatón cabezón: anda con rebote, da un saltito al esquivar y puede tener un bocadillo encima.</summary>
    public sealed class Pedestrian : MonoBehaviour, ISpeaker
    {
        [SerializeField] private Transform visual;
        [SerializeField] private Renderer[] shirtRenderers;
        [SerializeField] private Renderer[] skinRenderers;
        [SerializeField] private Renderer[] hairRenderers;
        [SerializeField] private float headHeight = 2.1f;

        private float bobPhase, hop;
        private Vector3 last;
        private MaterialPropertyBlock block;

        public Vector3 HeadPosition => transform.position + Vector3.up * headHeight;

        public void Dress(Color shirt, Color skin, Color hair)
        {
            block ??= new MaterialPropertyBlock();
            Tint(shirtRenderers, shirt);
            Tint(skinRenderers, skin);
            Tint(hairRenderers, hair);
        }

        private void Tint(Renderer[] renderers, Color c)
        {
            if (renderers == null) return;
            block.SetColor("_BaseColor", c);
            foreach (var r in renderers) if (r != null) r.SetPropertyBlock(block);
        }

        public void Hop() => hop = 0.5f;

        private LimbAnimator limbs;

        private void Update()
        {
            if (limbs == null) limbs = GetComponent<LimbAnimator>();
            if (limbs != null) limbs.Pose = hop > 0 ? LimbPose.Cheer : LimbPose.Idle;
            var moved = transform.position - last;
            last = transform.position;
            bool moving = moved.sqrMagnitude > 0.00002f;
            bobPhase += Time.deltaTime * (moving ? 11f : 2f);
            hop = Mathf.Max(0, hop - Time.deltaTime);
            float jump = hop > 0 ? Mathf.Sin(hop / 0.5f * Mathf.PI) * 0.6f : 0;
            if (visual == null) return;
            visual.localPosition = new Vector3(0, (moving ? Mathf.Abs(Mathf.Sin(bobPhase)) * 0.08f : 0) + jump, 0);
            visual.localRotation = Quaternion.Euler(0, 0, moving ? Mathf.Sin(bobPhase) * 4f : 0);
        }
    }
}
