namespace ELearning.Application.Interfaces.Services;

public interface IUserPresenceService
{
    void UserConnected(int userId, string connectionId);
    void UserDisconnected(int userId, string connectionId);
    bool IsOnline(int userId);
    IReadOnlyCollection<int> GetOnlineUserIds();
}
