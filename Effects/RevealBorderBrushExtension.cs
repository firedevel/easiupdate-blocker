using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace EasiUpdateBlocker.Effects
{
    /// <summary>
    /// Win10 Fluent Reveal 聚光边框画刷（移植自参考程序 Walterlv.Windows.Effects）。
    /// 返回一个径向渐变画刷，其光源中心每帧跟随鼠标位置；
    /// 鼠标不在窗口内时中心被移到负无穷，因此边框不发光。
    /// 用法：BorderBrush="{effects:RevealBorderBrush Color=#66FFFFFF, Radius=90}"
    /// </summary>
    public class RevealBorderBrushExtension : MarkupExtension
    {
        public Color FallbackColor { get; set; } = Colors.White;
        public Color Color { get; set; } = Colors.White;
        public Transform Transform { get; set; } = Transform.Identity;
        public Transform RelativeTransform { get; set; } = Transform.Identity;
        public double Opacity { get; set; } = 1.0;
        public double Radius { get; set; } = 100.0;

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            var target = serviceProvider.GetService(typeof(IProvideValueTarget)) as IProvideValueTarget;
            if (target == null) return null;

            // 共享 DP 场景下必须返回扩展自身，让 WPF 对每个目标重新求值
            if (target.TargetObject.GetType().Name.EndsWith("SharedDp", StringComparison.Ordinal))
                return this;

            var element = target.TargetObject as FrameworkElement;
            if (element == null) return this;
            if (DesignerProperties.GetIsInDesignMode(element)) return new SolidColorBrush(FallbackColor);

            return CreateGlobalBrush(element);
        }

        private Brush CreateGlobalBrush(FrameworkElement element)
        {
            var brush = CreateRadialGradientBrush();
            if (GlobalRevealingElements == null)
            {
                CompositionTarget.Rendering -= OnRendering;
                CompositionTarget.Rendering += OnRendering;
                GlobalRevealingElements = new Dictionary<RadialGradientBrush, WeakReference<FrameworkElement>>();
            }
            GlobalRevealingElements.Add(brush, new WeakReference<FrameworkElement>(element));
            return brush;
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (GlobalRevealingElements == null) return;

            var dead = new List<RadialGradientBrush>();
            foreach (var pair in GlobalRevealingElements)
            {
                FrameworkElement element;
                if (pair.Value.TryGetTarget(out element))
                    UpdateBrush(pair.Key, Mouse.GetPosition(element));
                else
                    dead.Add(pair.Key);
            }
            foreach (var brush in dead) GlobalRevealingElements.Remove(brush);
        }

        private void UpdateBrush(RadialGradientBrush brush, Point origin)
        {
            // 鼠标/触控笔时才聚光；触摸模式下隐藏，避免误触时糊成一片
            if (IsUsingCursorPointerDevice())
            {
                brush.GradientOrigin = origin;
                brush.Center = origin;
            }
            else
            {
                brush.Center = new Point(double.NegativeInfinity, double.NegativeInfinity);
            }
        }

        private RadialGradientBrush CreateRadialGradientBrush()
        {
            return new RadialGradientBrush(Color, Colors.Transparent)
            {
                MappingMode = BrushMappingMode.Absolute,
                RadiusX = Radius,
                RadiusY = Radius,
                Opacity = Opacity,
                Transform = Transform,
                RelativeTransform = RelativeTransform,
                Center = new Point(double.NegativeInfinity, double.NegativeInfinity)
            };
        }

        private static bool IsUsingCursorPointerDevice()
        {
            var stylus = Stylus.CurrentStylusDevice;
            return stylus == null || stylus.TabletDevice.Type == TabletDeviceType.Stylus;
        }

        [ThreadStatic]
        private static Dictionary<RadialGradientBrush, WeakReference<FrameworkElement>> GlobalRevealingElements;
    }
}
