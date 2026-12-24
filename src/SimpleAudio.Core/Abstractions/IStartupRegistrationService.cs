using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for managing operating-system startup registration ("Start with Windows").
/// </summary>
public interface IStartupRegistrationService
{
    bool IsRegistered();

    OperationResult SetRegistered(bool isEnabled, bool startMinimized = true);
}
