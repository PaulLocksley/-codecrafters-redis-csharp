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
}