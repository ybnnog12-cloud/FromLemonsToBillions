using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Explicaciones flotantes (§14: "todo número con tooltip"). La propiedad tooltip de UI Toolkit solo funciona
    /// en el editor, así que aquí hay una capa propia: con ratón al pasar por encima y con mando al enfocar.
    /// </summary>
    public sealed class TooltipLayer
    {
        private readonly VisualElement root;
        private readonly Label box;
        private VisualElement owner;

        public TooltipLayer(VisualElement root)
        {
            this.root = root;
            box = new Label { name = "tooltip", pickingMode = PickingMode.Ignore };
            box.style.display = DisplayStyle.None;
            root.Add(box);
        }

        public void Attach(VisualElement target, Func<string> text)
        {
            target.AddToClassList("has-tip");
            target.RegisterCallback<PointerEnterEvent>(e => Show(target, text(), e.position));
            target.RegisterCallback<PointerMoveEvent>(e => { if (owner == target) Place(e.position); });
            target.RegisterCallback<PointerLeaveEvent>(_ => Hide(target));
            target.RegisterCallback<FocusInEvent>(_ => Show(target, text(), target.worldBound.center + new Vector2(0, target.worldBound.height / 2)));
            target.RegisterCallback<FocusOutEvent>(_ => Hide(target));
            target.RegisterCallback<DetachFromPanelEvent>(_ => Hide(target));
        }

        private void Show(VisualElement target, string text, Vector2 pos)
        {
            if (string.IsNullOrEmpty(text)) return;
            owner = target;
            box.text = text;
            box.style.display = DisplayStyle.Flex;
            box.BringToFront();
            Place(pos);
        }

        private void Place(Vector2 worldPos)
        {
            var local = root.WorldToLocal(worldPos);
            float x = Mathf.Min(local.x + 18, root.layout.width - 380);
            box.style.left = Mathf.Max(0, x);
            box.style.top = local.y + 22;
        }

        private void Hide(VisualElement target)
        {
            if (owner != target) return;
            owner = null;
            box.style.display = DisplayStyle.None;
        }

        public void HideAll()
        {
            owner = null;
            box.style.display = DisplayStyle.None;
        }
    }
}
