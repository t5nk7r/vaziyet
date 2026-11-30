namespace Vaziyet.Desktop.ViewModels;

/// <summary>Panodaki her kadranın ortak temeli: sıralamayı kaydetmek için anahtar, sürükleme durumu.</summary>
public abstract class DashboardItem(string key) : ObservableObject
{
    private bool _isDragging;

    /// <summary>Kalıcı kimlik (ör. "cpu", "clock", "gpu1"); kaydedilen sıralama bunu kullanır.</summary>
    public string Key { get; } = key;

    public bool IsDragging { get => _isDragging; set => Set(ref _isDragging, value); }
}
