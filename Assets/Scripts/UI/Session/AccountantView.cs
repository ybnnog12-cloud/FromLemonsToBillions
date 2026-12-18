using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Lemons.UI.Session
{
    /// <summary>Una línea del informe: concepto e importe ya formateados.</summary>
    public readonly struct ReportLine
    {
        public readonly string Label, Amount;
        public readonly bool Negative, Total;
        public ReportLine(string label, string amount, bool negative = false, bool total = false)
        {
            Label = label; Amount = amount; Negative = negative; Total = total;
        }
    }

    /// <summary>
    /// "Informe del contable" al volver (§13): cuánto tiempo has estado fuera, lo que han ganado tus gerentes,
    /// lo que se ha gastado y un comentario sarcástico. Un botón para cerrar; sin anuncios ni "doblar con vídeo".
    /// </summary>
    public sealed class AccountantView
    {
        public readonly VisualElement Root;
        public event Action Closed;
        private readonly VisualElement sheet;

        public AccountantView(VisualElement root)
        {
            Root = new VisualElement { name = "accountant" };
            root.Add(Root);
            sheet = new VisualElement { name = "accountant-sheet" };
            Root.Add(sheet);
            Root.style.display = DisplayStyle.None;
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;

        public void Show(string away, string note, IReadOnlyList<ReportLine> lines, string comment)
        {
            sheet.Clear();
            sheet.Add(new Label(Loc.T("accountant.title")) { name = "accountant-title" });
            sheet.Add(new Label(away) { name = "accountant-away" });
            if (!string.IsNullOrEmpty(note)) sheet.Add(new Label(note) { name = "accountant-note" });
            foreach (var l in lines)
            {
                var row = new VisualElement();
                row.AddToClassList("report-row");
                if (l.Total) row.AddToClassList("total");
                row.Add(new Label(l.Label));
                var amount = new Label(l.Amount);
                amount.AddToClassList(l.Negative ? "negative" : "positive");
                row.Add(amount);
                sheet.Add(row);
            }
            sheet.Add(new Label(comment) { name = "accountant-comment" });
            sheet.Add(new Label(Loc.T("accountant.signature")) { name = "accountant-signature" });
            var close = new Button(Close) { name = "accountant-close", text = Loc.T("accountant.close") };
            sheet.Add(close);
            Root.style.display = DisplayStyle.Flex;
            close.schedule.Execute(() => close.Focus());
        }

        public void Close()
        {
            if (!Visible) return;
            Root.style.display = DisplayStyle.None;
            Closed?.Invoke();
        }
    }
}
