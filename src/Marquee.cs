using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TodayReminder
{
    /// <summary>
    /// 單行文字，放不下時用「…」截斷；滑鼠移到整列（host）上就慢慢捲到最後，停一下再從頭來，移開恢復原狀。
    /// 這是使用者自己移過去才會動，而且是看全文的方法，所以不跟隨 Windows 的「動畫效果」設定。
    /// </summary>
    public class Marquee : Decorator
    {
        const double Speed = 75, StartPause = 0.4, EndPause = 1.5;
        readonly TextBlock text;
        readonly TranslateTransform move = new TranslateTransform();
        public bool Scrolling { get; private set; }
        /// <summary>要捲多遠才看得到結尾。</summary>
        public double Overflow { get; private set; }
        public double Offset => move.X;

        public Marquee(TextBlock text, UIElement host)
        {
            this.text = text; Child = text; ClipToBounds = true;
            text.TextWrapping = TextWrapping.NoWrap; text.TextTrimming = TextTrimming.CharacterEllipsis; text.RenderTransform = move;
            host.MouseEnter += (s, e) => Start(); host.MouseLeave += (s, e) => Stop();
            Unloaded += (s, e) => Stop();
        }

        public void Start()
        {
            if (Scrolling || ActualWidth <= 0) return;
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Overflow = Math.Ceiling(text.DesiredSize.Width - ActualWidth);
            InvalidateMeasure();
            if (Overflow <= 0) return;
            Scrolling = true; text.TextTrimming = TextTrimming.None;
            Func<double, KeyTime> at = s => KeyTime.FromTimeSpan(TimeSpan.FromSeconds(s));
            var end = StartPause + Overflow / Speed;
            var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            a.KeyFrames.Add(new LinearDoubleKeyFrame(0, at(0))); a.KeyFrames.Add(new LinearDoubleKeyFrame(0, at(StartPause)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(-Overflow, at(end))); a.KeyFrames.Add(new LinearDoubleKeyFrame(-Overflow, at(end + EndPause)));
            move.BeginAnimation(TranslateTransform.XProperty, a);
        }

        public void Stop()
        {
            if (!Scrolling) return;
            Scrolling = false; move.BeginAnimation(TranslateTransform.XProperty, null);
            text.TextTrimming = TextTrimming.CharacterEllipsis; InvalidateMeasure();
        }

        protected override Size MeasureOverride(Size s)
        {
            text.Measure(Scrolling ? new Size(double.PositiveInfinity, s.Height) : s);
            return new Size(Math.Min(text.DesiredSize.Width, s.Width), text.DesiredSize.Height);
        }

        protected override Size ArrangeOverride(Size s)
        {
            text.Arrange(new Rect(0, 0, Scrolling ? Math.Max(text.DesiredSize.Width, s.Width) : s.Width, s.Height));
            return s;
        }
    }
}
