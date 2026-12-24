using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;

namespace SimpleAudio.App.ViewModels;

public sealed partial class ProfileItemViewModel : ObservableObject
{
    private const string ComboDisplayPrefix = "Perfil: ";
    private const string ShortcutSeparator = " · Atajo: ";

    private readonly Action<ProfileId> _onApply;
    private readonly Func<ProfileId, Task> _onDuplicate;
    private readonly Func<ProfileId, Task> _onDelete;

    public ProfileId Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string ComboDisplayName { get; set; }

    [ObservableProperty]
    public partial string SummarySubtitle { get; set; }

    [ObservableProperty]
    public partial string Glyph { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    public ProfileItemViewModel(
        AudioProfile profile,
        bool isActive,
        Action<ProfileId> onApply,
        Func<ProfileId, Task> onDuplicate,
        Func<ProfileId, Task> onDelete)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(onApply);
        ArgumentNullException.ThrowIfNull(onDuplicate);
        ArgumentNullException.ThrowIfNull(onDelete);

        Id = profile.Id;
        _onApply = onApply;
        _onDuplicate = onDuplicate;
        _onDelete = onDelete;

        Name = string.Empty;
        ComboDisplayName = string.Empty;
        SummarySubtitle = string.Empty;
        Glyph = AudioProfile.DefaultIconGlyph;

        SyncFromModel(profile, isActive);
    }

    public void SyncFromModel(AudioProfile profile, bool isActive)
    {
        Name = profile.Name;
        ComboDisplayName = $"{ComboDisplayPrefix}{profile.Name}";
        SummarySubtitle = string.IsNullOrWhiteSpace(profile.Shortcut)
            ? profile.Description
            : $"{profile.Description}{ShortcutSeparator}{profile.Shortcut}";
        Glyph = string.IsNullOrWhiteSpace(profile.IconGlyph)
            ? AudioProfile.DefaultIconGlyph
            : profile.IconGlyph;
        IsActive = isActive;
    }

    [RelayCommand]
    private void Apply() => _onApply(Id);

    [RelayCommand]
    private Task DuplicateAsync() => _onDuplicate(Id);

    [RelayCommand]
    private Task DeleteAsync() => _onDelete(Id);
}
