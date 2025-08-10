using System.Collections.Concurrent;
using System.ComponentModel.Design;
using System.Net;
using System.Net.Sockets;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualBasic;

// You can use print statements as follows for debugging, they'll be visible when running tests.

static RedisCommand parseCommand(NetworkStream input)
{
    //*5 $4 echo $11 test\\r\\nsad $3 osd $2 so $1 s
    var input_list = new List<string>();
    var buffer = new Byte[1024];
    var segment_start = 0;
    var bytes_read = 0;
    while (true)
    {
        bytes_read = input.Read(buffer);
        segment_start = 0;
        for (int i = segment_start; i < bytes_read; i++)
        {
            if (buffer[i] == 13 && buffer[i + 1] == 10)
            {
                input_list.Add(Encoding.ASCII.GetString(buffer[segment_start..i]));
                i++;
                segment_start = i + 1;
            }
        }
        if (bytes_read != 1024) { break; }
        throw new NotImplementedException("haven't handled overflow case.");
    }

    if (input_list.Count == 0) { return new RedisCommand(RedisCommands.none, []); }

    var token_count = int.Parse(input_list[0][1..]);
    var argument_list = new List<string>();
    if (input_list.Count - 1 != token_count * 2) { throw new Exception("End of input early. or this isn't real."); }
    for (int i = 1; i < input_list.Count; i += 2)
    {
        if (int.Parse(input_list[i][1..]) != input_list[i + 1].Length) { throw new Exception("Input word length not quite right..."); }
        if (i == 1) { continue; }
        argument_list.Add(input_list[i + 1]);
    }
    Enum.TryParse(input_list[2].ToLower(), out RedisCommands command);
    return new RedisCommand(command, argument_list);
}

static string CreateBulkString(string inputString)
{
    return $"${inputString.Length}\r\n{inputString}\r\n";
}

var cache = new ConcurrentDictionary<string, CacheElement>();

static async Task handleConnection(TcpClient tcpClient, ConcurrentDictionary<string, CacheElement> cache)
{
    await using NetworkStream stream = tcpClient.GetStream();
    while (stream.CanRead)
    {
        var input = parseCommand(stream);
        var output_string = new StringBuilder();
        switch (input.Command)
        {
            case RedisCommands.ping:
                output_string.Append("+PONG\r\n");
                break;
            case RedisCommands.echo:
                output_string.AppendJoin("", input.Args.Select(arg => CreateBulkString(arg)));
                break;
            case RedisCommands.set:
                cache[input.Args[0]] = new CacheElement(value: input.Args[1]);
                output_string.Append("+OK\r\n");
                break;
            case RedisCommands.get:
                if (cache.TryGetValue(input.Args[0], out CacheElement cachedElement))
                {
                    output_string.Append(CreateBulkString(cachedElement.value));
                }
                else
                {
                    output_string.Append("$-1\r\n");
                }
                break;
        }
        stream.Write(Encoding.UTF8.GetBytes(output_string.ToString()));
    }

}

var server = new TcpListener(IPAddress.Any, 6379);
server.Start();
try
{
    while (true)
    {
        var client = await server.AcceptTcpClientAsync();
        _ = Task.Run(() => handleConnection(client, cache));
    }
}
finally
{
    server.Stop();
}


