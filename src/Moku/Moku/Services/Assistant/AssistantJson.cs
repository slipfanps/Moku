using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Moku.Services.Assistant;

[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal partial class AssistantJson : JsonSerializerContext
{
}
