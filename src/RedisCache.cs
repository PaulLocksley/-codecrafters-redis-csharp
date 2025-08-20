using System.Collections.Concurrent;
using System.ComponentModel;
using System.Data;
using System.Dynamic;
using System.Linq.Expressions;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Markup;

namespace codecrafters_redis.src;

internal class RedisCache
{
    private ConcurrentDictionary<string, CacheElement> _cache;
    private readonly ConcurrentDictionary<string, AsyncSignalQueue> _queues = new();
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

    private CacheElement? getCachedItem(string key)
    {
        var found = _cache.TryGetValue(key, out var cacheElement);
        if (!found) { return null; }
        if (cacheElement.Timeout is not null && cacheElement.Timeout <= DateTime.UtcNow)
        {
            _cache.TryRemove(key, out var _);
            return null;
        }
        return cacheElement;
    }

    public string? GetCacheValue(RedisCommand command)
    {
        var maybeCacheElement = getCachedItem(command.Args[0]);
        if (maybeCacheElement is null) { return null; }
        var realCacheElement = maybeCacheElement.Value; //where is this wrapper coming from?
        var converted_value = (string?)realCacheElement.Value ?? throw new Exception("wrong value for get string.");
        return converted_value;
    }

    public int RPush(RedisCommand command)
    {
        var maybeCacheElement = getCachedItem(command.Args[0]);
        var list = maybeCacheElement?.Value as List<string> ?? new List<string>();
        for (int i = 1; i < command.Args.Count; i++)
        {
            list.Add(command.Args[i]);
        }
        SetCacheList(command.Args[0], list);
        return list.Count;
    }
    public int LPush(RedisCommand command)
    {
        var maybeCacheElement = getCachedItem(command.Args[0]);
        var list = maybeCacheElement?.Value as List<string> ?? new List<string>();
        for (int i = 1; i < command.Args.Count; i++)
        {
            list = [.. list.Prepend(command.Args[i])];
        }
        SetCacheList(command.Args[0], list);
        return list.Count;
    }
    private void SetCacheList(string key, IList<string> list)
    {
        _cache[key] = new CacheElement(value: list);
        Task.Run(() =>
        {
            if (list.Count == 0) { return; }
            if (!_queues.ContainsKey(key))
            {
                _queues[key] = new AsyncSignalQueue();
            }
            _queues[key].Enqueue();
        });

    }

    public int LLen(RedisCommand command)
    {
        var maybeCacheElement = getCachedItem(command.Args[0]);
        var list = maybeCacheElement?.Value as List<string> ?? new List<string>();
        return list.Count;
    }

    public IList<string>? LPop(RedisCommand command)
    {
        var maybeCacheElement = getCachedItem(command.Args[0]);
        var list = maybeCacheElement?.Value as List<string> ?? null;
        if (list is null || list.Count == 0) { return null; }
        var items_to_remove = command.Args.Count > 1 ? int.Parse(command.Args[1]) : 1;
        var removedItems = list[0..(Math.Min(items_to_remove, list.Count))];
        list = items_to_remove < list.Count ? list[items_to_remove..] : [];
        SetCacheList(command.Args[0], list);
        return removedItems;
    }

    public async Task<(string key, string value)?> BLPop(RedisCommand command)
    {
        var keys = command.Args.ToArray()[..^1];
        var timeout = int.Parse(command.Args.Last());
        var tasks = new Dictionary<string, (Task<(string, string)> task, CancellationTokenSource cts)>();
        foreach (var key in keys)
        {
            var token = new CancellationTokenSource();
            tasks[key] = (Blpopkey(key, token.Token), token);
        }
        var completed_task = await Task.WhenAny(tasks.Values.Select(v => v.task));
        foreach (var item in tasks)
        {
            if (item.Value.task != completed_task)
            {
                item.Value.cts.Cancel();
            }
        }
        return await completed_task;
    }

    private async Task<(string, string)> Blpopkey(string key, CancellationToken token)
    {
        var maybeCacheElement = getCachedItem(key);
        var list = maybeCacheElement?.Value as List<string> ?? null;
        token.ThrowIfCancellationRequested();
        while (list is null || list.Count == 0)
        {
            try
            {
                if (!_queues.ContainsKey(key)) { _queues[key] = new AsyncSignalQueue(); }
                await _queues[key].WaitAsync(token);
                token.ThrowIfCancellationRequested();
                maybeCacheElement = getCachedItem(key);
                list = maybeCacheElement?.Value as List<string> ?? null;
            }
            catch (OperationCanceledException)
            {
                _queues[key].Enqueue();
                return ("", "");
            }
        }
        var removedItem = list[0];
        list = list.Count > 1 ? list[1..] : [];
        SetCacheList(key, list);
        return (key, removedItem);
    }
    public IList<string> ListRange(RedisCommand command)
    {
        var item = getCachedItem(command.Args[0]);
        if (item is null) { return []; }
        var items = item.Value.Value as List<string>;
        var startIndex = int.Parse(command.Args[1]);
        if (startIndex >= items!.Count) { return []; }
        var endIndex = int.Parse(command.Args[2]);
        if (startIndex < 0)
        {

            startIndex = Math.Max(items.Count + startIndex, 0);
        }
        if (endIndex < 0)
        {
            endIndex = Math.Max(items.Count + endIndex, 0);
        }
        endIndex = Math.Min(endIndex, items!.Count - 1);
        return items[startIndex..(endIndex + 1)];
    }

    public RedisCache()
    {
        _cache = new();
    }


}