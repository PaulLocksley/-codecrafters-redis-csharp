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
}

struct CacheElement(object value, DateTime? timeout = null)
{

    public DateTime? Timeout = timeout;
    public object Value = value;
}