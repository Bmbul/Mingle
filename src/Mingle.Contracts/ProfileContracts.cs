using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>A player's answers: question id → the answers picked.</summary>
public sealed record ProfileAnswers(Dictionary<string, List<string>> Answers);

/// <summary>Compile-time JSON for the profile; the published app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ProfileAnswers))]
[JsonSerializable(typeof(Dictionary<string, List<string>>))]
public sealed partial class ProfileJsonContext : JsonSerializerContext;
