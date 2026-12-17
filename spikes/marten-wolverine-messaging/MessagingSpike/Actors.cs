using System.Text.Json;
using System.Text.Json.Serialization;

namespace MessagingSpike;

// A participant that sends and receives messages. JSON and routes use the key, "kind:name"
[JsonConverter(typeof(ActorIdJsonConverter))]
public abstract record ActorId(string Kind, string Name)
{
    private static readonly Dictionary<string, Func<string, ActorId>> ByKind = new()
    {
        ["user"] = name => new UserId(name),
        ["agent"] = name => new AgentId(name),
        ["script"] = name => new ScriptId(name),
    };

    public string Key => $"{Kind}:{Name}";

    public static ActorId Parse(string key)
    {
        var parts = key.Split(':', 2);
        return ByKind[parts[0]](parts[1]);
    }

    public sealed override string ToString() => Key;
}

public sealed record UserId(string Name) : ActorId("user", Name);

public sealed record AgentId(string Name) : ActorId("agent", Name);

public sealed record ScriptId(string Name) : ActorId("script", Name);

public sealed class ActorIdJsonConverter : JsonConverter<ActorId>
{
    public override ActorId Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        ActorId.Parse(reader.GetString()!);

    public override void Write(Utf8JsonWriter writer, ActorId value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Key);
}
