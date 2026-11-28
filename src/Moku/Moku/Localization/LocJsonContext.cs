using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Moku.Localization;

[JsonSourceGenerationOptions(ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal partial class LocJsonContext : JsonSerializerContext
{
}
