using System.Net;
using System.Net.Sockets;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Text;

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.WriteLine("Logs from your program will appear here!");

// Uncomment this block to pass the first stage
TcpListener server = new TcpListener(IPAddress.Any, 6379);
static async Task handleConnection(TcpClient tcpClient)
{
    await using NetworkStream stream = tcpClient.GetStream();
    stream.Write(Encoding.UTF8.GetBytes("+PONG\r\n"));

}

server.Start();
try
{
    while (true)
    {
        Console.WriteLine("Looping.");
        var client = await server.AcceptTcpClientAsync();
        _ = Task.Run(() => handleConnection(client));
    }
}
finally
{
    server.Stop();
}


