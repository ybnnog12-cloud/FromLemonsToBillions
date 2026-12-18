using System;
using Lemons.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lemons.Game.Input
{
    /// <summary>
    /// Acciones del juego definidas en código (§4): teclado y ratón + mando completo desde el primer hito.
    /// Mapas: Player (andar), Minigame (trabajar en una estación) y Global (pausa y panel de gestión).
    /// </summary>
    public sealed class LemonsInput : IDisposable
    {
        public readonly InputActionAsset Asset;
        public readonly InputActionMap Player, Minigame, Global;

        public readonly InputAction Move, Look, Sprint, Jump, Interact, Upgrade, Vehicle;
        public readonly InputAction Squeeze, Stir, StirStick, Confirm, Skip, Leave;
        public readonly InputAction Pause, Panel, Map;
        /// <summary>Mando: B vuelve atrás en los menús; LB/RB cambian de pestaña.</summary>
        public readonly InputAction Back, TabPrev, TabNext;
        /// <summary>Clic izquierdo o gatillo, sostenido (arrastrar en los minijuegos de tacos, lavado y arte latte).</summary>
        public readonly InputAction Press, Point, PointStick;

        /// <summary>Último dispositivo usado: cambia los rótulos de botones.</summary>
        public bool UsingGamepad { get; private set; }

        public LemonsInput()
        {
            Asset = ScriptableObject.CreateInstance<InputActionAsset>();
            Player = Asset.AddActionMap("Player");
            Minigame = Asset.AddActionMap("Minigame");
            Global = Asset.AddActionMap("Global");

            Move = Player.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick");

            Look = Player.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            Look.AddBinding("<Mouse>/delta");
            Look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=300,y=300)");

            Sprint = Player.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            Sprint.AddBinding("<Gamepad>/leftStickPress");
            Jump = Player.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            Jump.AddBinding("<Gamepad>/buttonSouth");
            Interact = Player.AddAction("Interact", InputActionType.Button, "<Keyboard>/e");
            Interact.AddBinding("<Gamepad>/buttonWest");
            Upgrade = Player.AddAction("Upgrade", InputActionType.Button, "<Keyboard>/r");
            Upgrade.AddBinding("<Gamepad>/buttonNorth");
            Vehicle = Player.AddAction("Vehicle", InputActionType.Button, "<Keyboard>/f");
            Vehicle.AddBinding("<Gamepad>/rightShoulder");

            Squeeze = Minigame.AddAction("Squeeze", InputActionType.Button, "<Mouse>/leftButton");
            Squeeze.AddBinding("<Gamepad>/rightTrigger");
            Stir = Minigame.AddAction("Stir", InputActionType.PassThrough, "<Mouse>/scroll/y", expectedControlLayout: "Axis");
            StirStick = Minigame.AddAction("StirStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlLayout: "Vector2");
            Confirm = Minigame.AddAction("Confirm", InputActionType.Button, "<Mouse>/leftButton");
            Confirm.AddBinding("<Gamepad>/buttonSouth");
            Confirm.AddBinding("<Gamepad>/rightTrigger");
            Skip = Minigame.AddAction("Skip", InputActionType.Button, "<Keyboard>/e");
            Skip.AddBinding("<Gamepad>/buttonWest");
            Leave = Minigame.AddAction("Leave", InputActionType.Button, "<Mouse>/rightButton");
            Leave.AddBinding("<Gamepad>/buttonEast");
            Press = Minigame.AddAction("Press", InputActionType.Button, "<Mouse>/leftButton");
            Press.AddBinding("<Gamepad>/rightTrigger");
            Press.AddBinding("<Gamepad>/buttonSouth");
            Point = Minigame.AddAction("Point", InputActionType.PassThrough, "<Pointer>/position", expectedControlLayout: "Vector2");
            PointStick = Minigame.AddAction("PointStick", InputActionType.Value, "<Gamepad>/leftStick", expectedControlLayout: "Vector2");

            Pause = Global.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            Pause.AddBinding("<Gamepad>/start");
            Panel = Global.AddAction("Panel", InputActionType.Button, "<Keyboard>/tab");
            Panel.AddBinding("<Gamepad>/select");
            Map = Global.AddAction("Map", InputActionType.Button, "<Keyboard>/m");
            Map.AddBinding("<Gamepad>/dpad/up");
            Back = Global.AddAction("Back", InputActionType.Button, "<Gamepad>/buttonEast");
            TabPrev = Global.AddAction("TabPrev", InputActionType.Button, "<Gamepad>/leftShoulder");
            TabNext = Global.AddAction("TabNext", InputActionType.Button, "<Gamepad>/rightShoulder");

            foreach (var map in Asset.actionMaps) map.actionTriggered += OnAnyAction;
            Global.Enable();
            UseGameplay();
        }

        private void OnAnyAction(InputAction.CallbackContext ctx)
        {
            var device = ctx.control?.device;
            if (device is Gamepad) UsingGamepad = true;
            else if (device is Keyboard || device is Mouse) UsingGamepad = false;
        }

        public void UseGameplay() { Minigame.Disable(); Player.Enable(); }
        public void UseMinigame() { Player.Disable(); Minigame.Enable(); }
        public void UseMenu() { Player.Disable(); Minigame.Disable(); }

        /// <summary>Muescas de remover este fotograma: rueda del ratón o círculos con el stick derecho.</summary>
        public double StirNotches(float dt, float stickNotchesPerSecond)
        {
            float wheel = Stir.ReadValue<float>();
            // La rueda da 120 por muesca en Windows y ±1 en otros sistemas: se cuenta al menos una muesca por evento.
            double notches = Mathf.Abs(wheel) < 0.01f ? 0 : Mathf.Max(1f, Mathf.Round(Mathf.Abs(wheel) / 120f));
            notches += StirStick.ReadValue<Vector2>().magnitude * stickNotchesPerSecond * dt;
            return notches;
        }

        // Rótulos de botón para los textos de ayuda.
        public string InteractKey => UsingGamepad ? "X" : "E";
        public string UpgradeKey => UsingGamepad ? "Y" : "R";
        public string SqueezeKey => UsingGamepad ? "RT" : Loc.T("key.mouseLeft");
        public string ConfirmKey => UsingGamepad ? "A" : Loc.T("key.mouseLeft");
        public string StirKey => UsingGamepad ? Loc.T("key.stick") : Loc.T("key.wheel");
        public string SkipKey => UsingGamepad ? "X" : "E";
        public string LeaveKey => UsingGamepad ? "B" : Loc.T("key.mouseRight");
        public string PanelKey => UsingGamepad ? Loc.T("key.select") : Loc.T("key.panel");
        public string VehicleKey => UsingGamepad ? "RB" : "F";
        public string MapKey => UsingGamepad ? Loc.T("key.dpadUp") : "M";
        public string PressKey => UsingGamepad ? "RT" : Loc.T("key.mouseLeft");

        public void Dispose()
        {
            foreach (var map in Asset.actionMaps) map.actionTriggered -= OnAnyAction;
            Asset.Disable();
            UnityEngine.Object.Destroy(Asset);
        }
    }
}
