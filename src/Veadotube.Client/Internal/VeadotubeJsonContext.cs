using System.Text.Json;
using System.Text.Json.Serialization;

namespace Veadotube.Client.Internal;

/// <summary>How the messages are written and read.</summary>
[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    AllowDuplicateProperties = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    NumberHandling = JsonNumberHandling.Strict,
    PropertyNameCaseInsensitive = false,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true
)]
[JsonSerializable(typeof(BooleanCommand))]
[JsonSerializable(typeof(BooleanMessage))]
[JsonSerializable(typeof(ChannelMessage))]
[JsonSerializable(typeof(InstanceFile))]
[JsonSerializable(typeof(NodeCommand))]
[JsonSerializable(typeof(NumberCommand))]
[JsonSerializable(typeof(NumberMessage))]
[JsonSerializable(typeof(StateCommand))]
[JsonSerializable(typeof(StateMessage))]
internal sealed partial class VeadotubeJsonContext : JsonSerializerContext;
