using System.Collections.Concurrent;
using System.Data;
using System.Dynamic;

namespace codecrafters_redis.src;

internal class RedisCache
{
    private ConcurrentDictionary<string, CacheElement> _cache;

    private IDictionary<string, string> parseSetArguments(IList<string> argument_list)
    {
        var known_commands = new string[] { "px" };
        var kvs = new Dictionary<string, string>();
        for (int i = 2; i < argument_list.Count; i++)
        {
            if (known_commands.Contains(argument_list[i]))
            {
                kvs[argument_list[i]] = argument_list[i + 1];
            }
        }
        return kvs;
    }

    public bool SetCacheValue(RedisCommand command)
    {
        var key = command.Args[0];
        var value = command.Args[1];
        var _kvs = parseSetArguments(command.Args);
        DateTime? timeout = null;
        if (_kvs.TryGetValue("px", out var timeout_milliseconds))
        {
            timeout = DateTime.UtcNow + TimeSpan.FromMilliseconds(double.Parse(timeout_milliseconds));
        }
        _cache[key] = new CacheElement(value: value, timeout: timeout);
        return true;
    }


    public string? GetCacheValue(RedisCommand command)
    {
        var found = _cache.TryGetValue(command.Args[0], out var cacheElement);
        if (!found) { return null; }
        if (cacheElement.timeout is not null && cacheElement.timeout <= DateTime.UtcNow)
        {
            _cache.TryRemove(command.Args[0], out var _);
            return null;
        }
        return cacheElement.value;
    }

    public RedisCache()
    {
        _cache = new();
    }


}