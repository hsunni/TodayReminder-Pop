using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace TodayReminder
{
    public static class Theme
    {
        // 配色取自撕日曆：平日藍、週六綠、週日紅。主色會跟著日期換，所以用資源鍵，不用固定的筆刷。
        public const string Accent = "Accent", Tint = "Tint", TintText = "TintText";
        public static readonly Brush Text = B("#1B2738"), Muted = B("#5C687C"), Surface = B("#F1F4F7"),
            Line = B("#DCE2EA"), Danger = B("#B3261E"), White = B("#FCFDFE"), OnBand = Brushes.White;

        public static readonly FontFamily Font = new FontFamily("Microsoft JhengHei UI, Segoe UI, Noto Sans CJK TC");

        /// <summary>切換日期時的翻頁動畫。跟隨 Windows 的「動畫效果」設定。</summary>
        public static bool Motion = SystemParameters.ClientAreaAnimation;

        static readonly Brush[] Weekday = { B("#23519B"), B("#E6EDF7"), B("#1D4482") }, Saturday = { B("#1B7348"), B("#E3F1E9"), B("#155C39") }, Sunday = { B("#BE2F38"), B("#FBE9EA"), B("#97232B") };

        /// <summary>把一個視窗（或共用的樣式）換成某一天的顏色。</summary>
        public static void SetDay(ResourceDictionary r, DateTime day)
        {
            var p = day.DayOfWeek == DayOfWeek.Sunday ? Sunday : day.DayOfWeek == DayOfWeek.Saturday ? Saturday : Weekday;
            if (r.Contains(Accent) && r[Accent] == p[0]) return;
            r[Accent] = p[0]; r[Tint] = p[1]; r[TintText] = p[2];
        }

        public static T Use<T>(this T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }

        static Brush B(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }

        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Base' TargetType='Button'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Padding' Value='16,8'/>
    <Setter Property='BorderThickness' Value='0'/>
    <Setter Property='BorderBrush' Value='Transparent'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='6' BorderThickness='1.5' BorderBrush='{TemplateBinding BorderBrush}' Padding='{TemplateBinding Padding}'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.82'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.65'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
    <Style.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='#1B2738'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Primary' TargetType='Button' BasedOn='{StaticResource Base}'>
    <Setter Property='Background' Value='{DynamicResource Accent}'/><Setter Property='Foreground' Value='White'/><Setter Property='FontWeight' Value='SemiBold'/>
  </Style>
  <Style x:Key='Soft' TargetType='Button' BasedOn='{StaticResource Base}'>
    <Setter Property='Background' Value='{DynamicResource Tint}'/><Setter Property='Foreground' Value='{DynamicResource TintText}'/>
  </Style>
  <Style x:Key='Chip' TargetType='Button' BasedOn='{StaticResource Base}'>
    <Setter Property='Background' Value='{DynamicResource Tint}'/><Setter Property='Foreground' Value='{DynamicResource TintText}'/><Setter Property='FontSize' Value='12'/><Setter Property='Padding' Value='8,3'/>
  </Style>
  <Style x:Key='Icon' TargetType='Button' BasedOn='{StaticResource Base}'>
    <Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#5C687C'/><Setter Property='Padding' Value='7,3'/>
  </Style>
  <Style x:Key='Time' TargetType='Button' BasedOn='{StaticResource Chip}'>
    <Setter Property='FontSize' Value='16'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Padding' Value='8,1'/>
  </Style>
  <Style x:Key='Quiet' TargetType='Button' BasedOn='{StaticResource Chip}'>
    <Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='#5C687C'/>
    <Style.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='{DynamicResource Tint}'/><Setter Property='Foreground' Value='{DynamicResource TintText}'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Start' TargetType='Button' BasedOn='{StaticResource Quiet}'>
    <Setter Property='BorderBrush' Value='#DCE2EA'/>
    <Style.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='#1B2738'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Started' TargetType='Button' BasedOn='{StaticResource Chip}'>
    <Setter Property='Background' Value='{DynamicResource Accent}'/><Setter Property='Foreground' Value='White'/><Setter Property='FontWeight' Value='SemiBold'/>
  </Style>
  <Style x:Key='Band' TargetType='Button' BasedOn='{StaticResource Icon}'>
    <Setter Property='Foreground' Value='White'/>
    <Style.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='White'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#33FFFFFF'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='BandChip' TargetType='Button' BasedOn='{StaticResource Chip}'>
    <Setter Property='Background' Value='#33FFFFFF'/><Setter Property='Foreground' Value='White'/>
    <Style.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='White'/></Trigger></Style.Triggers>
  </Style>
  <Style x:Key='Grip' TargetType='Thumb'>
    <Setter Property='Width' Value='9'/><Setter Property='Margin' Value='11,20'/><Setter Property='Cursor' Value='SizeWE'/><Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Thumb'>
        <Border Background='Transparent'><Border x:Name='bar' Width='4' MaxHeight='36' CornerRadius='2' Background='{DynamicResource Accent}' Opacity='0'/></Border>
        <ControlTemplate.Triggers>
          <DataTrigger Binding='{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType=Window}}' Value='True'><Setter TargetName='bar' Property='Opacity' Value='0.35'/></DataTrigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Opacity' Value='1'/></Trigger>
          <Trigger Property='IsDragging' Value='True'><Setter TargetName='bar' Property='Opacity' Value='1'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='CheckBox'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <StackPanel Orientation='Horizontal' Background='Transparent'>
          <Border x:Name='r' Width='20' Height='20' CornerRadius='5' BorderThickness='1.8' BorderBrush='#7C889C' Background='White'>
            <Grid>
              <Border x:Name='half' Width='8.2' HorizontalAlignment='Left' CornerRadius='3,0,0,3' Background='{DynamicResource Accent}' Visibility='Collapsed'/>
              <Path x:Name='c' Data='M 4,8 L 7.2,11.2 L 12.4,5' Stroke='White' StrokeThickness='2' Visibility='Collapsed'/>
            </Grid>
          </Border>
          <ContentPresenter Margin='8,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='r' Property='BorderBrush' Value='#1B2738'/></Trigger>
          <Trigger Property='IsChecked' Value='{x:Null}'>
            <Setter TargetName='r' Property='BorderBrush' Value='{DynamicResource Accent}'/><Setter TargetName='half' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='r' Property='Background' Value='{DynamicResource Accent}'/><Setter TargetName='r' Property='BorderBrush' Value='{DynamicResource Accent}'/>
            <Setter TargetName='c' Property='Visibility' Value='Visible'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='FullText' TargetType='ToolTip'>
    <Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='FontSize' Value='14'/><Setter Property='Foreground' Value='#1B2738'/><Setter Property='MaxWidth' Value='380'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ToolTip'>
        <Border Background='White' BorderBrush='#7C889C' BorderThickness='1' Padding='10,6'><ContentPresenter/></Border>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='ContextMenu'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='Foreground' Value='#1B2738'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ContextMenu'>
        <Border Margin='12' Background='White' BorderBrush='#DCE2EA' BorderThickness='1' CornerRadius='10' Padding='5'>
          <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='2' Opacity='0.2'/></Border.Effect>
          <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
        </Border>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='MenuItem'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='MenuItem'>
        <Border x:Name='b' Background='Transparent' CornerRadius='8' Padding='10,8,18,8'>
          <Grid>
            <Grid.ColumnDefinitions><ColumnDefinition Width='26'/><ColumnDefinition/></Grid.ColumnDefinitions>
            <ContentPresenter x:Name='i' ContentSource='Icon' HorizontalAlignment='Left' VerticalAlignment='Center'/>
            <Path x:Name='c' Data='M 1,6 L 5,10 L 12,2' Stroke='{DynamicResource Accent}' StrokeThickness='2' HorizontalAlignment='Left' VerticalAlignment='Center' Visibility='Collapsed'/>
            <ContentPresenter x:Name='h' Grid.Column='1' ContentSource='Header' VerticalAlignment='Center'/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Tint}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'><Setter TargetName='c' Property='Visibility' Value='Visible'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Foreground' Value='{DynamicResource TintText}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Foreground' Value='#5C687C'/><Setter Property='FontSize' Value='12'/><Setter TargetName='b' Property='Padding' Value='10,5,18,3'/><Setter TargetName='h' Property='Grid.Column' Value='0'/><Setter TargetName='h' Property='Grid.ColumnSpan' Value='2'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Separator'><Border Height='1' Background='#E9ECF3' Margin='10,5'/></ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='OverridesDefaultStyle' Value='True'/>
    <Setter Property='Width' Value='10'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True' Margin='4,0,0,0'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#C3CADB' CornerRadius='3'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

        static ResourceDictionary dict;
        public static ResourceDictionary Dict => dict ?? (dict = Load());

        static ResourceDictionary Load() { var d = (ResourceDictionary)XamlReader.Parse(Xaml); SetDay(d, DateTime.Today); return d; }

        public static NumText Num(string text, double size, Brush color = null)
        {
            var n = new NumText(size) { Text = text };
            if (color != null) n.SetValue(NumText.ForegroundProperty, color);
            return n;
        }

        /// <summary>視窗上緣的日曆色帶，底下是一排撕線孔。</summary>
        public static Grid Band(UIElement content, Thickness padding)
        {
            var hole = new GeometryDrawing(White, null, new EllipseGeometry(new Point(6, 4), 3, 3));
            var holes = new DrawingBrush(hole) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 12, 4), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 12, 4) };
            var g = new Grid();
            g.Children.Add(new Border { CornerRadius = new CornerRadius(12, 12, 0, 0), Padding = padding, Child = content }.Use(Border.BackgroundProperty, Accent));
            g.Children.Add(new System.Windows.Shapes.Rectangle { Height = 4, Fill = holes, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false });
            return g;
        }

        public static Button Button(string text, string style, Action click, string tip = null)
        {
            var b = new Button { Content = Glyph(text), Style = (Style)Dict[style] };
            if (tip != null) { b.ToolTip = tip; System.Windows.Automation.AutomationProperties.SetName(b, tip); }
            b.Click += (s, e) => click();
            return b;
        }

        // 圖示自己畫，不依賴電腦上有沒有符號字型。
        static string Shape(string name)
        {
            switch (name)
            {
                case "✕": return "M 1,1 L 11,11 M 11,1 L 1,11";
                case "□": return "M 1,1 L 11,1 L 11,11 L 1,11 Z";
                case "–": return "M 1,6 L 11,6";
                case "＋": return "M 1,6 L 11,6 M 6,1 L 6,11";
                case "☰": return "M 0,2 L 16,2 M 0,8 L 16,8 M 0,14 L 16,14";
                case "↵": return "M 13,1 L 13,8 L 2,8 M 6,4 L 2,8 L 6,12";
                case "‹": return "M 8,1 L 3,6 L 8,11";
                case "›": return "M 3,1 L 8,6 L 3,11";
                case "暫停": return "M 3,1 L 3,12 M 9,1 L 9,12";
                case "恢復": return "M 3,1 L 11,6.5 L 3,12 Z";
                case "設定": return "M 0,3 L 13,3 M 0,10 L 13,10 M 4,0.5 L 4,5.5 M 9,7.5 L 9,12.5";
                case "日曆": return "M 1,2.5 L 12,2.5 L 12,12 L 1,12 Z M 1,5.5 L 12,5.5 M 4,0.5 L 4,3.5 M 9,0.5 L 9,3.5";
                case "信件": return "M 0.5,2 L 12.5,2 L 12.5,11.5 L 0.5,11.5 Z M 0.5,2.5 L 6.5,7.5 L 12.5,2.5";
                case "結束": return "M 6.5,0.5 L 6.5,6 M 3.2,2.6 A 5.2,5.2 0 1 0 9.8,2.6";
                case "略過": return "M 1,1.5 L 7,6.5 L 1,11.5 Z M 11,1.5 L 11,11.5";
                default: return null;
            }
        }

        public static FrameworkElement MenuIcon(string name) => new System.Windows.Shapes.Path { Data = Geometry.Parse(Shape(name)), StrokeThickness = 1.6, Stroke = Muted };

        public static ContextMenu Menu()
        {
            var m = new ContextMenu { FontFamily = Font };
            m.Resources.MergedDictionaries.Add(Dict);
            return m;
        }

        /// <summary>認得的符號轉成向量圖示，其他文字照原樣。</summary>
        public static object Glyph(string text)
        {
            var d = Shape(text);
            if (d == null) return text;
            var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(d), StrokeThickness = 1.6, SnapsToDevicePixels = true, Margin = new Thickness(2, 4, 2, 4) };
            p.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1) });
            return p;
        }

        public static TextBlock Label(string text, double size = 14, Brush color = null, bool bold = false) => new TextBlock
        {
            Text = text, FontSize = size, Foreground = color ?? Text, TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center,
        };

        /// <summary>標題加右上角的 ✕。這些視窗沒有系統標題列，所以每個都要用它，才一定關得掉。</summary>
        public static DockPanel Header(TextBlock title, Action close, string tip = "關閉", string style = "Icon")
        {
            var d = new DockPanel();
            var x = Button("✕", style, close, tip);
            x.MinWidth = 34; x.MinHeight = 30; x.Margin = new Thickness(8, -6, -8, -4); x.VerticalAlignment = VerticalAlignment.Top;
            if (style == "Band") { x.Margin = new Thickness(8, -4, -6, -4); x.VerticalAlignment = VerticalAlignment.Center; }
            DockPanel.SetDock(x, Dock.Right); d.Children.Add(x); d.Children.Add(title);
            return d;
        }

        /// <summary>有灰色提示字的輸入框。</summary>
        public static Grid Input(TextBox box, string hint, double size = 16)
        {
            box.FontSize = size; box.BorderThickness = new Thickness(0); box.Background = Brushes.Transparent;
            box.Foreground = Text; box.VerticalContentAlignment = VerticalAlignment.Center; box.Padding = new Thickness(0);
            var h = Label(hint, size, Muted); h.IsHitTestVisible = false; h.TextWrapping = TextWrapping.NoWrap;
            h.TextTrimming = TextTrimming.CharacterEllipsis; h.Margin = new Thickness(3, 0, 0, 0);
            box.TextChanged += (s, e) => h.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            // 注音等輸入法還在組字時，也要先把提示字藏起來。
            TextCompositionManager.AddPreviewTextInputStartHandler(box, (s, e) => h.Visibility = Visibility.Collapsed);
            var inner = new Grid(); inner.Children.Add(h); inner.Children.Add(box);
            var border = new Border { Background = Surface, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), BorderBrush = Line, Padding = new Thickness(10, size > 14 ? 9 : 6, 10, size > 14 ? 9 : 6), Child = inner };
            box.GotKeyboardFocus += (s, e) => border.Use(Border.BorderBrushProperty, Accent);
            box.LostKeyboardFocus += (s, e) => border.BorderBrush = Line;
            var g = new Grid(); g.Children.Add(border);
            return g;
        }

        /// <summary>無邊框、圓角、可拖動的卡片視窗。</summary>
        public static Border Card(Window w, UIElement content, double padding = 24)
        {
            w.Resources.MergedDictionaries.Add(Dict);
            w.WindowStyle = WindowStyle.None; w.AllowsTransparency = true; w.Background = Brushes.Transparent;
            w.ResizeMode = ResizeMode.NoResize; w.ShowInTaskbar = false; w.UseLayoutRounding = true;
            w.FontFamily = Font;
            w.Icon = AppIcon.Image;
            var card = new Border
            {
                Background = White, CornerRadius = new CornerRadius(12), Margin = new Thickness(14), Padding = new Thickness(padding),
                Child = content,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.34, Color = Color.FromRgb(20, 32, 52) },
            };
            card.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) try { w.DragMove(); } catch (InvalidOperationException) { } };
            w.Content = card;
            return card;
        }

        public static void Center(Window w)
        {
            var a = SystemParameters.WorkArea;
            w.Left = a.Left + (a.Width - w.ActualWidth) / 2;
            w.Top = a.Top + (a.Height - w.ActualHeight) / 2;
        }

        /// <summary>視窗大小改變時維持在主螢幕正中間，除非使用者拖走了。</summary>
        public static void KeepCentered(Window w)
        {
            var moved = false; double lastL = double.NaN, lastT = double.NaN;
            w.MaxHeight = SystemParameters.WorkArea.Height;
            w.SizeChanged += (s, e) =>
            {
                if (!double.IsNaN(lastL) && (Math.Abs(w.Left - lastL) > 2 || Math.Abs(w.Top - lastT) > 2)) moved = true;
                if (moved || w.WindowState == WindowState.Minimized || w.SizeToContent == SizeToContent.Manual) return;
                var a = SystemParameters.WorkArea;
                w.Left = lastL = a.Left + (a.Width - w.ActualWidth) / 2;
                w.Top = lastT = a.Top + (a.Height - w.ActualHeight) / 2;
            };
        }
    }

    public static class AppIcon
    {
        static ImageSource image;
        public static System.IO.Stream Open() => typeof(AppIcon).Assembly.GetManifestResourceStream("app.ico");
        public static ImageSource Image
        {
            get
            {
                if (image == null)
                    using (var s = Open())
                        image = System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                return image;
            }
        }
    }
}
