using System;
using Lemons.Game.Npc;
using UnityEngine;
using UnityEngine.AI;

namespace Lemons.Game.Customers
{
    /// <summary>Un cliente cabezón que anda con NavMesh, hace cola, recibe su limonada y se va (§3, §16.3).</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class Customer : MonoBehaviour, ISpeaker
    {
        [SerializeField] private Transform visual;
        [SerializeField] private Renderer[] shirtRenderers;
        [SerializeField] private Renderer[] skinRenderers;
        [SerializeField] private Renderer[] hairRenderers;
        [SerializeField] private Transform cup;
        [SerializeField] private float headHeight = 2.1f;

        private NavMeshAgent agent;
        private Vector3 target;
        private Vector3? faceTowards;
        private float bobPhase;
        private MaterialPropertyBlock block;
        private Action<Customer> onArrivedAtExit;
        private bool leaving;

        public bool Arrived { get; private set; }
        /// <summary>Da saltitos en el sitio (huelguistas coreando).</summary>
        public bool Cheering { get; set; }
        /// <summary>Se ha cansado de esperar: se va pisando fuerte.</summary>
        public bool Angry { get; set; }
        /// <summary>Empleado en su puesto: mueve los brazos sobre el mostrador.</summary>
        public bool Working { get; set; }
        private LimbAnimator limbs;
        public Vector3 HeadPosition => transform.position + Vector3.up * headHeight;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            limbs = GetComponent<LimbAnimator>();
            block ??= new MaterialPropertyBlock();
        }

        /// <summary>Colores de ropa, piel y pelo; los elige el gestor con su propio azar.</summary>
        public void Dress(Color shirt, Color skin, Color hair)
        {
            Tint(shirtRenderers, shirt);
            Tint(skinRenderers, skin);
            Tint(hairRenderers, hair);
        }

        private void Tint(Renderer[] renderers, Color c)
        {
            if (renderers == null) return;
            // Puede llamarse antes de Awake (el prefab nace desactivado).
            block ??= new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            foreach (var r in renderers) if (r != null) r.SetPropertyBlock(block);
        }

        public void Spawn(Vector3 position, float speed)
        {
            leaving = false;
            Cheering = false;
            Angry = false;
            Arrived = false;
            onArrivedAtExit = null;
            faceTowards = null;
            if (cup != null) cup.gameObject.SetActive(false);
            // El prefab está desactivado: se coloca antes de activarlo para que el agente nazca sobre el NavMesh.
            transform.position = position;
            gameObject.SetActive(true);
            agent.Warp(position);
            agent.speed = speed;
        }

        /// <summary>Ir a un hueco de la cola y mirar hacia <paramref name="face"/> al llegar.</summary>
        public void GoTo(Vector3 destination, Vector3? face)
        {
            target = destination;
            faceTowards = face;
            Arrived = false;
            if (agent.isOnNavMesh) agent.SetDestination(destination);
        }

        /// <summary>Irse con la limonada (o sin ella, si solo pasaba por aquí).</summary>
        public void Leave(Vector3 exit, bool withCup, Action<Customer> done)
        {
            leaving = true;
            onArrivedAtExit = done;
            if (cup != null) cup.gameObject.SetActive(withCup);
            GoTo(exit, null);
        }

        private void Update()
        {
            if (limbs != null) limbs.Pose = Angry ? LimbPose.Angry : Cheering ? LimbPose.Cheer : Working ? LimbPose.Work : LimbPose.Idle;
            if (!agent.isOnNavMesh) return;
            bool moving = agent.velocity.sqrMagnitude > 0.05f;
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f)
            {
                if (leaving) { leaving = false; onArrivedAtExit?.Invoke(this); return; }
                Arrived = true;
                if (faceTowards.HasValue)
                {
                    var dir = faceTowards.Value - transform.position;
                    dir.y = 0;
                    if (dir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
                }
            }
            // Andares con rebote: más gracioso que una animación de esqueleto en M2.
            if (visual != null)
            {
                bobPhase += moving ? Time.deltaTime * 11f : Time.deltaTime * 2f;
                if (Cheering && !moving) bobPhase += Time.deltaTime * 4f;
                float bob = moving ? Mathf.Abs(Mathf.Sin(bobPhase)) * 0.08f
                    : Cheering ? Mathf.Abs(Mathf.Sin(bobPhase)) * 0.12f : Mathf.Sin(bobPhase) * 0.015f;
                visual.localPosition = new Vector3(0, bob, 0);
                visual.localRotation = Quaternion.Euler(0, 0, moving ? Mathf.Sin(bobPhase) * 4f : 0);
            }
        }
    }
}
