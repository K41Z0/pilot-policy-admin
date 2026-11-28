using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The one codec of the policy document: the source-generated serializer of ARCHITECTURE.md §4.11.
/// </summary>
/// <remarks>
/// <para>
/// No reflection-based serialization and no third-party JSON library: a WebAssembly payload trimmed for size
/// cannot afford either, and a source-generated context is what makes the export trimming-safe. The shape of
/// the output — camel case, two-space indent, <c>\n</c> line endings — is docs/policy-document.md §5, so two
/// exports of the same draft are byte-identical and diffable.
/// </para>
/// <para>
/// Reading is the other half of the same contract (docs/policy-document.md §6): the options of the context
/// reject a member the application does not know and a required member that is missing or null, so a file
/// written by another version of the format fails as a shape rather than arriving as a policy with a field
/// quietly dropped.
/// </para>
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

    /// <summary>Reads a document as untrusted input (docs/policy-document.md §6, steps 1 and 2).</summary>
    /// <param name="json">The text of the file.</param>
    /// <returns>The document, or the reason the text is not one.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public static Result<PolicyDocument> Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return Result.Failure<PolicyDocument>(
                Error.Of(DocumentErrors.InvalidJson, exception.Message));
        }

        using (parsed)
        {
            try
            {
                PolicyDocument? document = parsed.RootElement.Deserialize(PolicyDocumentJsonContext.Default.PolicyDocument);
                return document is null
                    ? Result.Failure<PolicyDocument>(
                        Error.Of(DocumentErrors.InvalidJson, "The text is the JSON null, not a policy document."))
                    : Result.Success(document);
            }
            catch (JsonException exception)
            {
                // An unknown member, a missing required member and a value of another type are the same
                // refusal at this step: the text is not the shape of a policy (docs/policy-document.md §6).
                return Result.Failure<PolicyDocument>(
                    Error.Of(DocumentErrors.UnknownMember, exception.Message));
            }
        }
    }
}

/// <summary>The source-generated metadata of the policy document.</summary>
/// <remarks>
/// The options are strict in both directions: <see cref="JsonUnmappedMemberHandling.Disallow"/> refuses a
/// member the format does not declare, <see cref="JsonSourceGenerationOptionsAttribute.RespectNullableAnnotations"/>
/// refuses a null where the document requires a value, and a duplicate property is refused rather than
/// silently taking the last one.
/// </remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(PolicyDocument))]
public sealed partial class PolicyDocumentJsonContext : JsonSerializerContext;
