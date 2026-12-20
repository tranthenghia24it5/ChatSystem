using System.Windows;
using ChatSystem.Client.Network;
using ChatSystem.Client.Services;

namespace ChatSystem.Client;

public partial class App : Application
{
    /// <summary>Ket noi TCP duy nhat cua Client, dung chung cho moi man hinh.</summary>
    public static TcpChatClient Client { get; } = new();
    public static ClientConfig Config { get; } = ClientConfig.Load();

    protected override void OnExit(ExitEventArgs e)
    {
        Client.Disconnect();
        base.OnExit(e);
    }
}