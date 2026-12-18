using Lemons.Core.Events;
using Lemons.Core.Tutorial;
using Lemons.UI;
using UnityEngine;

namespace Lemons.Game.Shop
{
    /// <summary>Al terminar el tutorial, un aviso cuenta que en la Calle Mayor hay un bazar (§11.3).</summary>
    public sealed class BazaarHint : MonoBehaviour
    {
        [SerializeField] private GameBootstrap boot;
        [SerializeField] private HudPresenter hud;

        private void Start() => boot.Ctx.Sim.Events.Subscribe<TutorialStepEvent>(OnStep);

        private void OnDestroy()
        {
            if (boot != null && boot.Ctx != null) boot.Ctx.Sim.Events.Unsubscribe<TutorialStepEvent>(OnStep);
        }

        private void OnStep(TutorialStepEvent e)
        {
            if (e.Step == TutorialStep.SaveGoal) hud.Notify(Loc.T("shop.hint"), 9f);
        }
    }
}
