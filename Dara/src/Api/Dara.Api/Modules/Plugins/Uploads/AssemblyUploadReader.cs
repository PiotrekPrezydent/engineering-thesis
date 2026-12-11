using System.Text.Json;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Values;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace Dara.Api.Modules.Plugins.Uploads;

// the form of a new plugin or release: the bytes of the one file in "file" and the optional json of "documentation"
// (the shape of ChangeDocumentationRequest); it does not look into the file, the reader of the module does
public sealed class AssemblyUploadReader
{
    private readonly PluginUploadOptions _options;
    private readonly JsonSerializerOptions _json;

    public AssemblyUploadReader(IOptions<PluginUploadOptions> options, IOptions<JsonOptions> json)
    {
        _options = options.Value;
        _json = json.Value.SerializerOptions;
    }

    public long MaxUploadBytes => _options.MaxUploadBytes;

    // the limit of the whole request on the route: the file and room for the documentation and the other fields
    public long MaxRequestBytes => _options.MaxUploadBytes + 1024 * 1024;

    public async Task<Upload> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
            return Upload.Refused(ApiProblems.BadRequest(CommonErrorCodes.RuleBroken, "the request must be a multipart form"));

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Upload.Refused(TooLarge());
        }
        catch (InvalidDataException)
        {
            // the form limits of the route
            return Upload.Refused(TooLarge());
        }

        var file = form.Files.GetFile(PluginFormFields.File);
        if (file is null || file.Length == 0)
            return Upload.Refused(ApiProblems.BadRequest(CommonErrorCodes.RuleBroken, $"the form has no file in the field '{PluginFormFields.File}'"));

        if (file.Length > _options.MaxUploadBytes)
            return Upload.Refused(TooLarge());

        ChangeDocumentationRequest? documentation = null;
        var documentationJson = form[PluginFormFields.Documentation].ToString();
        if (!string.IsNullOrWhiteSpace(documentationJson))
        {
            try
            {
                documentation = JsonSerializer.Deserialize<ChangeDocumentationRequest>(documentationJson, _json);
            }
            catch (JsonException e)
            {
                return Upload.Refused(ApiProblems.BadRequest(CommonErrorCodes.RuleBroken,
                    $"the field '{PluginFormFields.Documentation}' is not the json of the documentation: {e.Message}"));
            }
        }

        using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream, cancellationToken);

        return new Upload(form, stream.ToArray(), documentation, null);
    }

    private ProblemHttpResult TooLarge()
    {
        return ApiProblems.Of(StatusCodes.Status413PayloadTooLarge, PluginsErrorCodes.FileTooLarge,
            $"the file may have at most {_options.MaxUploadBytes} bytes");
    }

    // Problem is set when the form is refused, the other fields are empty then
    public sealed record Upload(IFormCollection? Form, byte[] Assembly, ChangeDocumentationRequest? Documentation, ProblemHttpResult? Problem)
    {
        public static Upload Refused(ProblemHttpResult problem)
        {
            return new Upload(null, [], null, problem);
        }
    }
}
