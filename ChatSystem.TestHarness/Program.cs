using System.Linq;
using System.Net.Sockets;
using ChatSystem.Server.Core;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Helpers;
using ChatSystem.Shared.Protocol;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var cfg = ServerConfig.Load();
var log = new ServerLog();
log.Logged += e => Console.WriteLine($"[{e.Time:HH:mm:ss}] [{e.Level}] {e.Message}");

var host = await ServerBootstrap.CreateAsync(cfg, log);   // ket noi MySQL that
host.Start(cfg.Port);

// Che do chi chay Server (khong chay bo test): dotnet run --project ChatSystem.TestHarness -- serve
if (args.Contains("serve"))
{
    Console.WriteLine($"Server dang chay tai cong {cfg.Port}. Nhan Enter de dung.");
    Console.ReadLine();
    await host.StopAsync();
    return;
}

string user = "test" + Random.Shared.Next(1000, 9999);
const string pass = "Matkhau123";

async Task<NetworkStream> Connect()
{
    var c = new TcpClient();
    await c.ConnectAsync("127.0.0.1", cfg.Port);
    return c.GetStream();
}

async Task<AuthResponse> Call(NetworkStream s, ushort cmd, object req)
{
    await PacketHelper.SendAsync(s, Packet.FromObject(cmd, req));
    var reply = await PacketHelper.ReadFromStreamAsync(s);
    return reply!.GetObject<AuthResponse>()!;
}

void Show(string label, AuthResponse r)
    => Console.WriteLine($"==> {label,-32} Success={r.Success} | {r.Message}");

var hash = PasswordHasher.Sha256Hex(pass);

var a = await Connect();
Show("1. Admin sai mat khau", await Call(a, CommandCodes.Auth_Login,
    new LoginRequest { Username = "admin", PasswordHash = PasswordHasher.Sha256Hex("sai") }));
Show($"2. Dang ky {user}", await Call(a, CommandCodes.Auth_Register,
    new RegisterRequest { Username = user, PasswordHash = hash, DisplayName = "Nguoi Test" }));
Show("3. Dang ky trung ten", await Call(a, CommandCodes.Auth_Register,
    new RegisterRequest { Username = user, PasswordHash = hash }));
Show("4. Login dung (may A)", await Call(a, CommandCodes.Auth_Login,
    new LoginRequest { Username = user, PasswordHash = hash }));

var b = await Connect();
Show("5. Login lan 2 (may B)", await Call(b, CommandCodes.Auth_Login,
    new LoginRequest { Username = user, PasswordHash = hash }));
var kick = await PacketHelper.ReadFromStreamAsync(a);
Console.WriteLine($"==> 6. May A nhan                 0x{kick!.Command:X4} {kick.GetText()}");

var c2 = await Connect();
Show("7. Login admin that (admin123)", await Call(c2, CommandCodes.Auth_Login,
    new LoginRequest { Username = "admin", PasswordHash = PasswordHasher.Sha256Hex("admin123") }));

Show("8. May B dang xuat", await Call(b, CommandCodes.Auth_Logout, new { }));
try
{
    var eof = await PacketHelper.ReadFromStreamAsync(b);
    Console.WriteLine(eof == null ? "==> 9. Server da dong ket noi B" : "==> 9. Con nhan duoc goi?");
}
catch (IOException) { Console.WriteLine("==> 9. Server da dong ket noi B"); }

await Task.Delay(500);
Console.WriteLine();
Console.WriteLine($"Server dang chay tai cong {cfg.Port}. Mo Client de thu, hoac nhan Enter de dung.");
Console.ReadLine();
await host.StopAsync();