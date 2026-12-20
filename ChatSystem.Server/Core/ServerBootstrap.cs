using System.Threading.Tasks;
using ChatSystem.Server.Data;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Handlers;
using ChatSystem.Server.Services;

namespace ChatSystem.Server.Core;

/// <summary>Noi lap rap toan bo Server (DB + Repository + Service + Handler).</summary>
public static class ServerBootstrap
{
    /// <summary>Dung cho giao dien Admin: tra ve ca bo doi tuong de hien thi va quan tri.</summary>
    public static async Task<ServerRuntime> CreateRuntimeAsync(ServerConfig config, ServerLog log)
    {
        var host = new TcpServerHost(log);
        var db = new DbConnectionFactory(config.ConnectionString);

        var users = new UserRepository(db);
        var friends = new FriendRepository(db);
        var messages = new MessageRepository(db);
        var stats = new StatsRepository(db);
        var blacklist = new BlacklistRepository(db);
        var logs = new LogRepository(db);
        var groups = new GroupRepository(db);
        var files = new FileRepository(db);

        var presence = new PresenceService(friends, host);
        var wordFilter = new WordFilterService(blacklist);
        await wordFilter.ReloadAsync();

        // Neu lan truoc Server tat dot ngot, tra tat ca user ve Offline
        await users.ResetAllOnlineAsync();

        new AuthHandler(users, host, presence).RegisterRoutes();
        new FriendHandler(friends, host).RegisterRoutes();
        new ChatHandler(messages, friends, groups, files, wordFilter, host).RegisterRoutes();
        new TranslateHandler(messages, groups, new TranslationService(config, log), wordFilter, host).RegisterRoutes();
        var storage = new FileStorageService(config, log);
        new FileHandler(storage, files, messages, friends, groups, host).RegisterRoutes();
        new GroupHandler(groups, messages, friends, wordFilter, host).RegisterRoutes();
        new ProfileHandler(new ProfileRepository(db), friends, wordFilter, storage, groups, host).RegisterRoutes();
        new PostHandler(new PostRepository(db), friends, wordFilter, storage, host).RegisterRoutes();
        var calls = new CallManager(host, config.MediaPort);
        calls.CallLog = new CallLogService(messages, groups, host);   // ghi tin "Cuoc goi ..." vao khung chat khi ket thuc
        var media = new MediaRelayServer(host, calls);
        new CallRelayHandler(calls, friends, groups, host).RegisterRoutes();
        host.SessionDisconnected += s =>
        {
            if (s.UserId is int uid) _ = calls.OnUserDisconnectedAsync(uid);   // mat ket noi chinh -> ket thuc cuoc goi
        };

        var logService = new LogService(log, logs);
        var admin = new AdminService(host, users, blacklist, wordFilter, groups);

        return new ServerRuntime(config, log, host, users, stats, blacklist, wordFilter, logService, admin, groups, calls, media);
    }

    /// <summary>Giu cho TestHarness (console): chi tra ve host, khong ghi log vao DB.</summary>
    public static async Task<TcpServerHost> CreateAsync(ServerConfig config, ServerLog log)
        => (await CreateRuntimeAsync(config, log)).Host;
}
