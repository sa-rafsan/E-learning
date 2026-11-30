using System.Collections.Concurrent;
using ELearning.Application.Interfaces.Services;

namespace ELearning.Web.Services;

public sealed class UserPresenceService : IUserPresenceService
{
    private readonly ConcurrentDictionary<int, HashSet<string>> _connections = new();

    public void UserConnected(int userId, string connectionId)
    {
        var set = _connections.GetOrAdd(userId, _ => []);
        lock (set)
        {
            set.Add(connectionId);
        }
    }

    public void UserDisconnected(int userId, string connectionId)
    {
        if (!_connections.TryGetValue(userId, out var set)) return;

        lock (set)
        {
            set.Remove(connectionId);
            if (set.Count == 0)
            {
                _connections.TryRemove(userId, out _);
            }
        }
    }

    public bool IsOnline(int userId)
    {
        return _connections.TryGetValue(userId, out var set) && set.Count > 0;
    }

    public IReadOnlyCollection<int> GetOnlineUserIds()
    {
        return _connections.Keys.ToList();
    }
}
