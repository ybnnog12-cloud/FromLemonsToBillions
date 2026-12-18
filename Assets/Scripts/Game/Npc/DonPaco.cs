using Lemons.Core.Events;
using Lemons.Core.Tutorial;
using Lemons.Game.Audio;
using Lemons.Game.Input;
using Lemons.Game.Player;
using Lemons.UI;
using UnityEngine;
using UnityEngine.AI;

namespace Lemons.Game.Npc
{
    /// <summary>
    /// Don Paco, el vecino que te regala el puesto (§15). Habla en galimatías con bocadillo traducido,
    /// presenta el minijuego y luego se sienta en su banco a comentar tus progresos.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class DonPaco : Interactable, ISpeaker
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private SfxPlayer sfx;
        [SerializeField] private HudPresenter hud;
        [SerializeField] private Transform bench;
        [SerializeField] private Transform head;
        [SerializeField] private Transform player;
        [SerializeField] private float voicePitch = 0.8f;

        private static readonly string[] IntroLines = { "paco.1", "paco.2", "paco.3" };
        private NavMeshAgent agent;
        private int introIndex;
        private bool walkingToBench;

        public Vector3 HeadPosition => head.position + Vector3.up * 0.35f;
        public int IntroLinesHeard => introIndex;

        private void Awake() => agent = GetComponent<NavMeshAgent>();

        private void Start() => boot.Ctx.Sim.Events.Subscribe<TutorialStepEvent>(OnStep);

        private void OnDestroy()
        {
            if (boot != null && boot.Ctx != null) boot.Ctx.Sim.Events.Unsubscribe<TutorialStepEvent>(OnStep);
        }

        public override string Prompt(LemonsInput input) => Loc.T("prompt.talk", input.InteractKey);

        public override void Interact()
        {
            if (boot.Ctx.Tutorial.Step == TutorialStep.MeetPaco)
            {
                Say(IntroLines[introIndex]);
                introIndex++;
                if (introIndex >= IntroLines.Length)
                {
                    boot.Ctx.Tutorial.TalkedToPaco();
                    walkingToBench = true;
                }
            }
            else Say("paco.idle");
        }

        private void OnStep(TutorialStepEvent e)
        {
            if (e.Step == TutorialStep.FirstUpgrade) Say("paco.afterSale");
            else if (e.Step == TutorialStep.FirstHire) Say("paco.afterUpgrade");
            else if (e.Step == TutorialStep.SaveGoal) Say("paco.afterHire");
        }

        private void Say(string key)
        {
            string text = Loc.T(key);
            hud.Speak(Loc.T("paco.name"), text, this, 5.5f);
            sfx.Speak(text, voicePitch);
        }

        private void Update()
        {
            // Mira al jugador mientras habla; se va al banco cuando ha terminado la presentación y ha callado.
            if (walkingToBench && !hud.IsSpeaking(this))
            {
                walkingToBench = false;
                if (agent.isOnNavMesh) agent.SetDestination(bench.position);
            }
            bool idle = !agent.isOnNavMesh || (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f);
            if (idle)
            {
                Vector3 look = hud.IsSpeaking(this) || boot.Ctx.Tutorial.Step == TutorialStep.MeetPaco ? player.position : transform.position + bench.forward;
                var dir = look - transform.position;
                dir.y = 0;
                if (dir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 4f);
            }
        }
    }
}
