using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace TodayReminder
{
    class Glyph
    {
        public readonly double Width; public readonly Geometry Shape;
        public Glyph(double width, string path) { Width = width; Shape = Geometry.Parse(path); Shape.Freeze(); }
    }

    /// <summary>
    /// 時間和日期的窄體數字。直接畫向量外框，不內嵌字型檔：WPF 載入內嵌字型時可能讓程式卡住。
    /// 數字以外的字（例如「週日」）用一般介面字型。
    /// </summary>
    public class NumText : FrameworkElement
    {
        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(NumText),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
        readonly double size;
        string text = "";

        public NumText(double size) { this.size = size; VerticalAlignment = VerticalAlignment.Center; }

        public string Text
        {
            get { return text; }
            set
            {
                if (text == value) return;
                text = value; System.Windows.Automation.AutomationProperties.SetName(this, value);
                InvalidateMeasure(); InvalidateVisual();
            }
        }

        double Cap => size * Digits.CapHeight / 1000;
        double Baseline => Math.Round(size * 0.12 + Cap);

        /// <summary>逐段走過文字：數字給外框，其他的給一般文字。最後回傳總寬度。</summary>
        double Walk(Action<double, Glyph, FormattedText> draw)
        {
            double x = 0; var k = size / 1000;
            for (var i = 0; i < text.Length;)
            {
                Glyph g;
                if (text[i] == ' ') { x += size * 0.2; i++; continue; }
                if (Digits.Map.TryGetValue(text[i], out g)) { draw?.Invoke(x, g, null); x += g.Width * k; i++; continue; }
                var start = i;
                while (i < text.Length && text[i] != ' ' && !Digits.Map.ContainsKey(text[i])) i++;
#pragma warning disable CS0618
                var f = new FormattedText(text.Substring(start, i - start), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(Theme.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size * 0.84, (Brush)GetValue(ForegroundProperty));
#pragma warning restore CS0618
                draw?.Invoke(x, null, f); x += f.WidthIncludingTrailingWhitespace;
            }
            return x;
        }

        protected override Size MeasureOverride(Size available) => new Size(Math.Ceiling(Walk(null)), Math.Ceiling(Baseline + size * 0.16));

        protected override void OnRender(DrawingContext d)
        {
            var brush = (Brush)GetValue(ForegroundProperty); var k = size / 1000;
            Walk((x, g, f) =>
            {
                if (f != null) { d.DrawText(f, new Point(x, Baseline - f.Baseline + size * 0.03)); return; }
                d.PushTransform(new MatrixTransform(k, 0, 0, k, x, Baseline)); d.DrawGeometry(brush, null, g.Shape); d.Pop();
            });
        }
    }
}
