using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using PilotPolicyAdmin.Domain.Common;

namespace PilotPolicyAdmin.Application.Documents;

/// <summary>
/// The one codec of the phase-2 policy file: the source-generated serializer of ARCHITECTURE.md §4.11.
/// </summary>
/// <remarks>
/// <para>
/// The same rules as the document of phase 1: no reflection-based serialization, camel case, two-space
/// indent, <c>\n</c> line endings, so two writings of the same policy are byte-identical and diffable — which
/// is what makes a stored policy comparable with the one it replaced.
/// </para>
/// <para>
/// Reading is the strict half: a member the format does not declare, a required member that is missing or
/// null and a duplicate property are refused as a shape. What the shape cannot express — the format version,
/// the version chain, the arithmetic of the journal — is the reader's business
/// (<see cref="PolicyFileDocumentReader"/>).
/// </para>
/// </remarks>
public static class PolicyFileDocumentJson
{
    private static readonly JsonSerializerOptions Options = new(PolicyFileDocumentJsonContext.Default.Options)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes the file as the JSON a store keeps or a reader downloads.</summary>
    /// <param name="document">The file.</param>
    /// <returns>The JSON text of the file.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static string Serialize(PolicyFileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return JsonSerializer.Serialize(document, Options);
    }

    /// <summary>Reads a file as untrusted input: the shape only, before any rule is applied.</summary>
    /// <param name="json">The text of the file.</param>
    /// <returns>The file, or the reason the text is not one.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public static Result<PolicyFileDocument> Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return Result.Failure<PolicyFileDocument>(Error.Of(DocumentErrors.InvalidJson, exception.Message));
        }

        using (parsed)
        {
            try
            {
                PolicyFileDocument? document = parsed.RootElement.Deserialize(PolicyFileDocumentJsonContext.Default.PolicyFileDocument);
                return document is null
                    ? Result.Failure<PolicyFileDocument>(Error.Of(
                        DocumentErrors.InvalidJson,
                        "The text is the JSON null, not a policy file."))
                    : Result.Success(document);
            }
            catch (JsonException exception)
            {
                // An unknown member, a missing required member and a value of another type are one refusal:
                // the text is not the shape of a policy file (docs/phase2-domain.md §11).
                return Result.Failure<PolicyFileDocument>(Error.Of(DocumentErrors.UnknownMember, exception.Message));
            }
        }
    }
}

/// <summary>The source-generated metadata of the phase-2 policy file.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(PolicyFileDocument))]
public sealed partial class PolicyFileDocumentJsonContext : JsonSerializerContext;
