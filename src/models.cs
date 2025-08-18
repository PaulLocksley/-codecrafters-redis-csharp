class RedisCommand(RedisCommands command, IList<string> args)
{
    public RedisCommands Command = command;
    public IList<string> Args = args;
}

public enum RedisCommands
{
    echo,
    ping,
    none,
    set,
    get,
    rpush,
    lpush,
    lrange,
    llen,
    lpop,
    blpop,
}

struct CacheElement(object value, DateTime? timeout = null)
{

    public DateTime? Timeout = timeout;
    public object Value = value;
}


public class AsyncSignalQueue
{
    private readonly SemaphoreSlim _semaphore = new(0);

    public void Enqueue()
    {
        _semaphore.Release();
    }

    public async Task WaitAsync(CancellationToken ct = default)
    {
        await _semaphore.WaitAsync(ct);
    }
}
