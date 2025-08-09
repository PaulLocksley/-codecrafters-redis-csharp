using System.ComponentModel.Design;
using System.Net;
using System.Net.Sockets;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.VisualBasic;

// You can use print statements as follows for debugging, they'll be visible when running tests.
Console.WriteLine("Logs from your program will appear here!");

// Uncomment this block to pass the first stage
TcpListener server = new TcpListener(IPAddress.Any, 6379);
static async Task handleConnection(TcpClient tcpClient)
{
    await using NetworkStream stream = tcpClient.GetStream();
    while (stream.CanRead)
    {
        var buffer = new Byte[1024];
        var input_length = stream.Read(buffer);
        var input_text = Encoding.ASCII.GetString(buffer[0..input_length]);
        var commands = input_text.Split();
        if (input_text.Contains("PING"))
        {
            stream.Write(Encoding.UTF8.GetBytes("+PONG\r\n"));
        }
    }

}

server.Start();
try
{
    while (true)
    {
        var client = await server.AcceptTcpClientAsync();
        _ = Task.Run(() => handleConnection(client));
    }
}
finally
{
    server.Stop();
}


