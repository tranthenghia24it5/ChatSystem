using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;

namespace ChatSystem.Server.Core;

/// <summary>Tat ca doi tuong cua mot lan chay Server (de giao dien Admin su dung).</summary>
public sealed class ServerRuntime
{
    public ServerRuntime(ServerConfig config, ServerLog log, TcpServerHost host,
        UserRepository users, StatsRepository stats, BlacklistRepository blacklist,
        WordFilterService wordFilter, LogService logService, AdminService admin, GroupRepository groups,
        CallManager calls, MediaRelayServer media)
    {
        Groups = groups;
        Calls = calls;
        Media = media;
        Config = config;
        Log = log;
        Host = host;
        Users = users;
        Stats = stats;
        Blacklist = blacklist;
        WordFilter = wordFilter;
        LogService = logService;
        Admin = admin;
    }

    public ServerConfig Config { get; }
    public ServerLog Log { get; }
    public TcpServerHost Host { get; }
    public UserRepository Users { get; }
    public StatsRepository Stats { get; }
    public BlacklistRepository Blacklist { get; }
    public WordFilterService WordFilter { get; }
    public LogService LogService { get; }
    public AdminService Admin { get; }
    public GroupRepository Groups { get; }
    public CallManager Calls { get; }
    public MediaRelayServer Media { get; }
}
