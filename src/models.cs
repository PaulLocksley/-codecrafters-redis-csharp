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
}

struct CacheElement(string value, DateTime? timeout = null)
{

    public DateTime? timeout = timeout;
    public string value = value;
}