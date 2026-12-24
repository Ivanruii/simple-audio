using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.App.Services;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.App.ViewModels;

public sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly ProfileCoordinatorService _profileCoordinator;
    private readonly AudioRoutingStateStore _stateStore;
    private readonly IUiDispatcher _uiDispatcher;
    private ProfileId? _lastObservedActiveProfileId;

    public ObservableCollection<ProfileItemViewModel> Profiles { get; } = [];

    public ProfilesViewModel(
        ProfileCoordinatorService profileCoordinator,
        AudioRoutingStateStore stateStore,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(profileCoordinator);
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        _profileCoordinator = profileCoordinator;
        _stateStore = stateStore;
        _uiDispatcher = uiDispatcher;

        _profileCoordinator.ProfilesChanged += (_, _) => _uiDispatcher.TryEnqueue(Refresh);
        _stateStore.StateChanged += OnStateChanged;
        Refresh();
    }

    public Task<OperationResult<AudioProfile>> SaveCurrentStateAsync(
        string profileName,
        string? description = null,
        string? iconGlyph = null,
        CancellationToken cancellationToken = default)
    {
        return _profileCoordinator.SaveCurrentStateAsync(profileName, description, iconGlyph, cancellationToken);
    }

    [RelayCommand]
    private void ApplyProfile(ProfileId profileId) => _profileCoordinator.ApplyProfile(profileId);

    private void OnStateChanged(object? sender, RoutingSnapshot snapshot)
    {
        if (snapshot.ActiveProfileId == _lastObservedActiveProfileId)
        {
            return;
        }

        _uiDispatcher.TryEnqueue(() => UpdateActiveProfileIndicator(snapshot.ActiveProfileId));
    }

    private void UpdateActiveProfileIndicator(ProfileId? activeId)
    {
        _lastObservedActiveProfileId = activeId;
        foreach (ProfileItemViewModel profile in Profiles)
        {
            profile.IsActive = activeId.HasValue && profile.Id == activeId.Value;
        }
    }

    private void Refresh()
    {
        ProfileId? activeId = _stateStore.CurrentSnapshot.ActiveProfileId;
        _lastObservedActiveProfileId = activeId;
        Profiles.Clear();

        foreach (AudioProfile profile in _profileCoordinator.Profiles)
        {
            bool isActive = activeId.HasValue && activeId.Value == profile.Id;
            Profiles.Add(new ProfileItemViewModel(
                profile,
                isActive,
                id => _profileCoordinator.ApplyProfile(id),
                id => _profileCoordinator.DuplicateProfileAsync(id),
                id => _profileCoordinator.DeleteProfileAsync(id)));
        }
    }
}
