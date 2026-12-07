using System.Runtime.CompilerServices;
using System.Text;
using Avalonia.Controls;
using Markdig.Syntax.Inlines;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// A node that represents a link inline.
/// </summary>
public class LinkInlineNode() : InlinesNode<LinkInline>(new Link())
{
    /// <summary>
    /// Updates the link target, image source, and child inline content.
    /// </summary>
    /// <param name="documentNode">The owning document node.</param>
    /// <param name="linkInline">The Markdig link inline.</param>
    /// <param name="change">The source change being applied.</param>
    /// <param name="cancellationToken">The token used to cancel the update.</param>
    /// <returns><see langword="true"/> when the link remains valid.</returns>
    protected override bool UpdateCore(
        DocumentNode documentNode,
        LinkInline linkInline,
        in ObservableStringBuilderChangedEventArgs change,
        CancellationToken cancellationToken)
    {
        if (linkInline.Url == null) return false;

        var inlineHyperlink = Unsafe.As<Link>(Inline);
        Uri.TryCreate(linkInline.Url, UriKind.RelativeOrAbsolute, out var uri);

        if (linkInline.IsImage)
        {
            if (inlineHyperlink.ImageContent is null)
            {
                inlineHyperlink.ImageContent = new MarkdownImage
                {
                    Classes = { "Link" },
                };
            }

            if (uri is { IsAbsoluteUri: false })
            {
                if (documentNode.Owner.ImageBasePath is { } imageBasePath)
                {
                    // If the URL is a relative path, combine it with the base path
                    Uri.TryCreate(Path.GetFullPath(Path.Combine(imageBasePath, linkInline.Url)), UriKind.Absolute, out uri);
                }
                else
                {
                    // If no base path is set, set the URI to null, preventing unexpected behavior
                    uri = null;
                }
            }

            inlineHyperlink.HRef = uri;
            if (inlineHyperlink.ImageContent is MarkdownImage markdownImage)
            {
                markdownImage.AltText = ExtractAltText(linkInline);
                markdownImage.IsLinked = HasOuterLinkAncestor(linkInline);
                markdownImage.Source = uri?.ToString();
            }
            else if (inlineHyperlink.Image is { } image)
            {
                // Preserve images supplied through the existing Link.Image API across updates.
                AsyncImageLoader.SetSource(image, uri?.ToString());
            }
        }
        else
        {
            inlineHyperlink.HRef = uri;
            inlineHyperlink.Image = null;
            base.UpdateCore(documentNode, linkInline, change, cancellationToken);
        }

        return true;
    }

    private static bool HasOuterLinkAncestor(Inline inline)
    {
        for (var parent = inline.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is LinkInline { IsImage: false })
            {
                return true;
            }
        }

        return false;
    }

    private static string? ExtractAltText(ContainerInline container)
    {
        var sb = new StringBuilder();
        AppendPlainText(container, sb);
        var text = sb.ToString().Trim();
        return text.Length > 0 ? text : null;
    }

    private static void AppendPlainText(ContainerInline container, StringBuilder sb)
    {
        foreach (var child in container)
        {
            switch (child)
            {
                case LiteralInline literal:
                    sb.Append(literal.Content.AsSpan());
                    break;
                case Markdig.Syntax.Inlines.CodeInline code:
                    sb.Append(code.Content);
                    break;
                case LineBreakInline:
                    sb.Append(' ');
                    break;
                case HtmlEntityInline entity:
                    sb.Append(entity.Transcoded.AsSpan());
                    break;
                case AutolinkInline autolink:
                    sb.Append(autolink.Url);
                    break;
                case DelimiterInline delimiter:
                    sb.Append(delimiter.ToLiteral());
                    break;
                case ContainerInline nested:
                    AppendPlainText(nested, sb);
                    break;
            }
        }
    }
}
