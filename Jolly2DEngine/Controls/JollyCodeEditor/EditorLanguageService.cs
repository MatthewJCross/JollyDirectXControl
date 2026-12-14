using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Jolly2DEngine.Controls.JollyCodeEditor
{
    public sealed record EditorLanguageRequest(string Language, string Text, int CaretOffset, string? FilePath);

    public sealed record EditorCompletion(string DisplayText, string InsertText, string? Description = null);

    public interface IEditorLanguageService
    {
        Task<IReadOnlyList<EditorCompletion>> CompleteAsync(EditorLanguageRequest request, CancellationToken cancellationToken);

        Task<IReadOnlyList<EditorDiagnostic>> AnalyzeAsync(EditorLanguageRequest request, CancellationToken cancellationToken);

        Task<string?> GetTooltipAsync(EditorLanguageRequest request, CancellationToken cancellationToken);
    }
}
