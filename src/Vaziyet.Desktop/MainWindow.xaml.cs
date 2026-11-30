using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Vaziyet.Desktop.ViewModels;

namespace Vaziyet.Desktop;

/// <summary>
/// Kadranlar sürükle-bırak ile yeniden sıralanır: sürüklenen kart başka bir kartın
/// üzerine gelince anında oraya kayar; bırakınca sıra ayarlara kaydedilir.
/// </summary>
public partial class MainWindow : Window
{
    private const string DragFormat = "Vaziyet.DashboardItem";
    private Point _pressPoint;
    private DashboardItem? _pressed;

    public MainWindow()
    {
        InitializeComponent();
    }

    private MainViewModel? Vm => DataContext as MainViewModel;

    /// <summary>Başlıktaki ⚙ düğmesi; pencereyi App açar (tepsi menüsüyle aynı pencere).</summary>
    public event EventHandler? SettingsRequested;

    private void Settings_Click(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Tıklanan/üzerine gelinen görsel öğenin ait olduğu kadranı bulur.</summary>
    private DashboardItem? ItemAt(object source)
    {
        if (source is not DependencyObject d) return null;
        var container = ItemsControl.ContainerFromElement(Dashboard, d);
        return container is null ? null : Dashboard.ItemContainerGenerator.ItemFromContainer(container) as DashboardItem;
    }

    private void Dashboard_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressPoint = e.GetPosition(Dashboard);
        _pressed = ItemAt(e.OriginalSource);
    }

    private void Dashboard_MouseMove(object sender, MouseEventArgs e)
    {
        if (_pressed is null || e.LeftButton != MouseButtonState.Pressed) return;

        var delta = e.GetPosition(Dashboard) - _pressPoint;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var item = _pressed;
        _pressed = null;
        item.IsDragging = true;
        try
        {
            DragDrop.DoDragDrop(Dashboard, new DataObject(DragFormat, item), DragDropEffects.Move);
        }
        finally
        {
            item.IsDragging = false;
            Vm?.SaveOrder();
        }
    }

    private void Dashboard_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DragFormat) is not DashboardItem dragged)
        {
            e.Effects = DragDropEffects.None;
            return;
        }
        e.Effects = DragDropEffects.Move;
        if (ItemAt(e.OriginalSource) is { } target && target != dragged)
            Vm?.Move(dragged, target);
    }

    private void Dashboard_Drop(object sender, DragEventArgs e) => e.Handled = true;
}
