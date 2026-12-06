using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EasiUpdateBlocker;

public partial class MainWindow : Window
{
    private bool _busy;
    private bool _restoreMode;
    private bool _actionEnabled;
    private Color _actionColor = ColorFrom(0xC42B1C);

    public MainWindow()
    {
        InitializeComponent();
        // 标题栏（标题文字/图标/关闭按钮）与窗体圆角、阴影均由 Windows 原生绘制。
        RefreshAll();
    }

    private static Color ColorFrom(int rgb)
        => Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF));

    // ------------------------------------------------------------ 状态

    private void RefreshAll()
    {
        var snaps = Inspector.ReadAll();
        _restoreMode = Inspector.AnyBakPresent();
        int residual = snaps.Count(s => s.Exists);

        if (_restoreMode)
        {
            SetState("\uE73E", ColorFrom(0x107C41), "已禁用");
            SetAction("恢复更新", ColorFrom(0x0F6CBD), enabled: true);
        }
        else if (residual > 0)
        {
            SetState("\uE711", ColorFrom(0xC42B1C), "已启用");
            SetAction("禁用更新", ColorFrom(0xC42B1C), enabled: true);
        }
        else
        {
            SetState("\uE738", ColorFrom(0x8C8C8C), "未安装");
            SetAction("禁用更新", ColorFrom(0xA0A0A0), enabled: false);
        }

        ApplyColors();
    }

    private void SetState(string glyph, Color color, string text)
    {
        StateGlyph.Text = glyph;
        StateGlyph.Foreground = new SolidColorBrush(color);
        StateText.Text = text;
        StateText.Foreground = new SolidColorBrush(color);
    }

    private void SetAction(string text, Color color, bool enabled)
    {
        ActionButton.Content = text;
        _actionColor = color;
        _actionEnabled = enabled;
    }

    private void ApplyColors()
    {
        // 禁用/忙态一律用 IsEnabled，交给系统主题渲染禁用外观。
        RefreshButton.IsEnabled = !_busy;
        ActionButton.IsEnabled = _actionEnabled && !_busy;
        ActionButton.Background = new SolidColorBrush(_actionColor);
        ActionButton.Foreground = new SolidColorBrush(Colors.White);
    }

    // ------------------------------------------------------------ 交互

    private void RefreshButton_Click(object sender, RoutedEventArgs e) { if (!_busy) RefreshAll(); }

    private async void ActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !_actionEnabled) return;
        if (_restoreMode)
        {
            if (MessageBox.Show(this, "是否确认恢复更新服务？", "恢复更新", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            await RunAsync(() => Actions.Restore(_ => { }));
        }
        else
        {
            if (!Catalog.Services.Any(s => NativeSvc.Exists(s.Name))) return;
            if (MessageBox.Show(this, "是否确认禁用更新服务？", "禁用更新", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            await RunAsync(() => Actions.Disable(_ => { }));
        }
    }

    private async Task RunAsync(Action work)
    {
        _busy = true;
        ApplyColors();
        try { await Task.Run(work); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            _busy = false;
            RefreshAll();
        }
    }
}
