using System.Collections.Concurrent;
using System.ComponentModel.Design;
using System.Net;
using System.Net.Sockets;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualBasic;
namespace codecrafters_redis.src;

internal class Program
{
    private static async Task Main(string[] args)
    {
        static RedisCommand parseCommand(NetworkStream input)
        {
            //*5 $4 echo $11 test\\r\\nsad $3 osd $2 so $1 s
            var input_list = new List<string>();
            var buffer = new byte[1024];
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
        static string CreateListString(IList<string> list)
        {
            var output_string = new StringBuilder();
            output_string.Append($"*{list.Count}\r\n");
            foreach (var listElement in list)
            {
                output_string.Append(CreateBulkString(listElement));
            }
            return output_string.ToString();
        }
        static string CreateSmartListString(IList<string> list)
        {
            return list.Count == 1 ? CreateBulkString(list[0]) : CreateListString(list);
        }

        var cache = new RedisCache();

        static async Task handleConnection(TcpClient tcpClient, RedisCache cache)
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
                        cache.SetCacheValue(input);
                        output_string.Append("+OK\r\n");
                        break;
                    case RedisCommands.get:
                        var cache_value = cache.GetCacheValue(input);
                        output_string.Append(cache_value switch
                        {
                            null => "$-1\r\n",
                            _ => CreateBulkString(cache_value)
                        });
                        break;
                    case RedisCommands.rpush:
                        output_string.Append($":{cache.RPush(input)}\r\n");
                        break;
                    case RedisCommands.lpush:
                        output_string.Append($":{cache.LPush(input)}\r\n");
                        break;
                    case RedisCommands.llen:
                        output_string.Append($":{cache.LLen(input)}\r\n");
                        break;
                    case RedisCommands.lrange:
                        var list = cache.ListRange(input);
                        output_string.Append(CreateListString(list));
                        break;
                    case RedisCommands.lpop:
                        var list_item_value = cache.LPop(input);
                        output_string.Append(list_item_value switch
                        {
                            null => "$-1\r\n",
                            _ => CreateSmartListString(list_item_value)
                        });
                        break;
                    case RedisCommands.blpop:
                        var blist_item_value = await cache.BLPop(input);
                        output_string.Append(blist_item_value switch
                        {
                            null => "$-1\r\n",
                            _ => CreateSmartListString(blist_item_value)
                        });
                        break;
                    default:
                        output_string.Append("you dummy");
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
    }
}
