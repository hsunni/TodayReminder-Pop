using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace TodayReminder
{
    /// <summary>單行文字，放不下時截斷；滑鼠停在整列（host）上時，在滑鼠旁邊用提示框顯示全文。放得下就不出現。</summary>
    public class FullText : Decorator
    {
        readonly TextBlock text;
        readonly TextBlock full = new TextBlock { TextWrapping = TextWrapping.Wrap };
        public readonly ToolTip Tip;

        public FullText(TextBlock text, FrameworkElement host)
        {
            this.text = text; Child = text;
            text.TextWrapping = TextWrapping.NoWrap; text.TextTrimming = TextTrimming.CharacterEllipsis;
            Tip = new ToolTip { Content = full, Style = (Style)Theme.Dict["FullText"], FontFamily = Theme.Font, Placement = PlacementMode.Mouse };
            host.ToolTip = Tip;
            ToolTipService.SetInitialShowDelay(host, 300); ToolTipService.SetShowDuration(host, 60000);
            // 按鈕有自己的提示，事件會往上傳到這裡，不能一起擋掉。
            host.ToolTipOpening += (s, e) => { if (e.Source == host && !Prepare()) e.Handled = true; };
        }

        /// <summary>填好提示框的內容；文字沒有被截斷時回傳 false。</summary>
        public bool Prepare()
        {
            full.Text = text.Text;
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var cut = text.DesiredSize.Width > ActualWidth + 0.5;
            text.InvalidateMeasure(); InvalidateMeasure();
            return cut;
        }
    }
}
