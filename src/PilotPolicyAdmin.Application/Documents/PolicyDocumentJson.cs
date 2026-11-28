using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The one serializer of the policy document: the source-generated context of ARCHITECTURE.md §4.11.
/// </summary>
/// <remarks>
/// No reflection-based serialization and no third-party JSON library: a WebAssembly payload trimmed for size
/// cannot afford either, and a source-generated context is what makes the export trimming-safe. The shape of
/// the output — camel case, two-space indent, <c>\n</c> line endings — is docs/policy-document.md §5, so two
/// exports of the same draft are byte-identical and diffable.
/// </remarks>
public static class PolicyDocumentJson
{
    private static readonly JsonSerializerOptions Options = new(PolicyDocumentJsonContext.Default.Options)
    {
        // The document carries names, cities and coverage labels; escaping every non-ASCII character would
        // turn a Latvian name into an unreadable sequence, and the output is data, not HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes the document as the JSON a reader downloads.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The JSON text of the document.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static string Serialize(PolicyDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return JsonSerializer.Serialize(document, Options);
    }
}

/// <summary>The source-generated metadata of the policy document.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PolicyDocument))]
public sealed partial class PolicyDocumentJsonContext : JsonSerializerContext;
