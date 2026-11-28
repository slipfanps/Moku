using System.Text.Json.Serialization;
using Moku.Core.Diagnostics;

namespace Moku.Configuration;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(SurfaceSafetyState))]
internal partial class SurfaceSafetyJsonContext : JsonSerializerContext
{
}
