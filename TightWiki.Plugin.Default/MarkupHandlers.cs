using System.Text.RegularExpressions;
using System.Web;
using TightWiki.Plugin.Attributes;
using TightWiki.Plugin.Attributes.Handlers;
using TightWiki.Plugin.Engine;
using TightWiki.Plugin.Function;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Models;

namespace TightWiki.Plugin.Default
{
    /// <summary>
    /// Handler functions for various wiki operations.
    /// </summary>
    [TwPlugin("Markup Handlers", "Built-in markup handlers.", 1)]
    public class MarkupHandlers
    {
        //The order of transformations is important and is set by the precedence parameter
        //  of the attribute, the first thing we need to do is transform literals so that
        //  the content inside them is not transformed by any other handlers and is displayed
        //  verbatim on the page. For example, if we have a code block with some wiki markup
        //  inside it, we don't want that wiki markup to be transformed, we want it to be
        //  displayed as-is.

        /// <summary>
        /// Handles a literal string. This is used to prevent wiki processing on a given string.
        /// For example, #{this will be rendered verbatim}#.
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default literals handler",
            "Handles a literal string. This is used to prevent wiki processing on a given string.",
            precedence: 10, isLitePermissiable: true, isFirstChance: true)]
        [TwPluginRegularExpression(@"\#\{([\S\s]*?)\}\#")]
        public async Task<TwPluginResult> HandleLiterals(ITwEngineState state, TwOrderedMatch match)
        {
            string value = match.Value.Substring(2, match.Value.Length - 4);
            value = HttpUtility.HtmlEncode(value);

            return new TwPluginResult(value)
            {
                Instructions = [TwResultInstruction.DisallowNestedProcessing]
            };
        }

        /// <summary>
        /// Comments are not rendered on the page and are used for adding notes to the wiki source that are not visible to readers.
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default comment handler",
            "Comments are not rendered on the page and are used for adding notes to the wiki source that are not visible to readers.",
            precedence: 20, isFirstChance: true)]
        [TwPluginRegularExpression(@"\;\;.*")]
        public async Task<TwPluginResult> HandleComment(ITwEngineState state, TwOrderedMatch match)
        {
            return new TwPluginResult() { Instructions = [TwResultInstruction.TruncateTrailingLine] };
        }

        /// <summary>
        /// Transform headings. These are the basic HTML H1-H6 headings but they are saved for the building of the table of contents.
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default heading handler",
            "Transform headings. These are the basic HTML H1-H6 headings but they are saved for the building of the table of contents",
            precedence: 30)]
        [TwPluginRegularExpression(@"^(={2,}.*)", multiline: true)]
        public async Task<TwPluginResult> HandleWikiHeadings(ITwEngineState state, TwOrderedMatch match)
        {
            int headingMarkers = 0;
            foreach (char c in match.Value)
            {
                if (c != '=')
                {
                    break;
                }
                headingMarkers++;
            }
            if (headingMarkers >= 2)
            {
                string text = match.Value.Substring(headingMarkers).Trim().Trim(['=']).Trim();

                //A temporary id, the engine replaces it with one made from the anchor once all headings are known.
                string link = state.GetNextTagMarker("Toc");

                int depth = headingMarkers - 1;

                depth = Math.Clamp(depth, 1, 6);
                state.TableOfContents.Add(new TwTableOfContentsTag(headingMarkers - 1, match.Index, link, text) { Anchor = SectionAnchor(text) });
                string html = $"""<div class="tw-heading tw-heading-{depth}" id="{link}"><a href="#{link}">{text}</a></div>""";
                return new TwPluginResult(html);
            }

            return new TwPluginResult()
            {
                Instructions = [TwResultInstruction.Skip]
            };
        }

        /// <summary>
        /// The HTML id of the heading with the given text, which is also what a link to that section points to.
        /// Markup and capitalization are ignored, so [[#wi-fi]] finds the heading "== **Wi-Fi**".
        /// </summary>
        private static string SectionAnchor(string headingText)
        {
            //A link in a heading counts as the text it shows.
            var text = Regex.Replace(headingText, @"\[\[([^\],]*,\s*)?""?([^\],""]*)""?[^\]]*\]\]", "$2");
            text = Regex.Replace(text, @"<[^>]*>|Tw\|[^|]*\|wT|//|__|::", " ");

            return "h-" + TwNavigation.Clean(text).Replace('/', '_').Trim('_');
        }

        /// <summary>
        /// Gets or sets a wiki variable. Variables are stored in the wiki state and can be used to store temporary values during the processing of a page.
        /// They can be set with syntax like ${variableName=value} and retrieved with syntax like ${variableName}.
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default variable handler",
            "Gets or sets a wiki variable. Variables are stored in the wiki state and can be used to store temporary values during the processing of a page.",
            precedence: 40)]
        [TwPluginRegularExpression(@"(\$\{.+?\})")]
        public async Task<TwPluginResult> HandleVariable(ITwEngineState state, TwOrderedMatch match)
        {
            string key = match.Value.Trim(['{', '}', ' ', '\t', '$']);
            if (key.Contains('='))
            {
                var sections = key.Split('=');
                key = sections[0].Trim();
                var value = sections[1].Trim();

                if (!state.Variables.TryAdd(key, value))
                {
                    state.Variables[key] = value;
                }
                return new TwPluginResult() { Instructions = [TwResultInstruction.TruncateTrailingLine] };
            }
            else
            {
                if (state.Variables.TryGetValue(key, out string? value))
                {
                    return new TwPluginResult(value) { Instructions = [TwResultInstruction.TruncateTrailingLine] };
                }
                else
                {
                    throw new Exception($"The wiki variable {key} is not defined. It should be set with ##Set() before calling Get().");
                }
            }
        }

        /// <summary>
        /// Handles an external link. External links are links from the wiki to another site.
        /// They are specified with a full URL and optional link text or image, for example: [[http://example.com|Example Site]] or [[http://example.com|image:http://example.com/image.png]].
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default external link handler",
            "Handles an external link. External links are links from the wiki to another site.",
            precedence: 50, isLitePermissiable: true)]
        [TwPluginRegularExpression(@"(\[\[http\:\/\/.+?\]\])")]
        [TwPluginRegularExpression(@"(\[\[https\:\/\/.+?\]\])")]
        [TwPluginRegularExpression(@"(\[\[mailto\:.+?\]\])")]
        public async Task<TwPluginResult> HandleExternalLinks(ITwEngineState state, TwOrderedMatch match)
        {
            string link = match.Value.Substring(2, match.Value.Length - 4).Trim();
            var args = ParsedFunction.ParseArgumentsAddParenthesis(link);

            string? text = null;
            string? image = null;
            string hrefArgs = string.Empty;
            int imageScale = 100;

            if (args.Count > 1)
            {
                text = args[1];
                link = args[0];
                string imageTag = "image:";

                if (text.StartsWith(imageTag, StringComparison.InvariantCultureIgnoreCase))
                {
                    image = text.Substring(imageTag.Length).Trim();
                    text = null;
                }

                hrefArgs = ParseLinkOptions(args, match, "external", ref imageScale);
            }
            else
            {
                text = link;
            }

            if (string.IsNullOrEmpty(image))
            {
                return new TwPluginResult($"<a href=\"{link}\"{hrefArgs}>{text}</a>")
                {
                    Instructions = [TwResultInstruction.DisallowNestedProcessing]
                };
            }
            else
            {
                //Scale is only understood by the wiki's own image endpoint, so it is not appended to external image URLs.
                bool isExternalImage = image.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase)
                    || image.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase);
                var imageSrc = isExternalImage ? image : $"{image}?Scale={imageScale}";

                return new TwPluginResult($"<a href=\"{link}\"{hrefArgs}><img src=\"{imageSrc}\" border =\"0\"></a>")
                {
                    Instructions = [TwResultInstruction.DisallowNestedProcessing]
                };
            }
        }

        /// <summary>
        /// Parses the optional arguments that follow a link's target and text/image, returning the extra anchor attributes.
        /// This has to stay compatible with the old link syntax where the FIRST argument is the link, the SECOND is
        ///  the link text or image and the THIRD, when numeric, is the image scale. Any arguments after those can be
        ///  in any order, but must be prefixed with a tag like "target:" to be recognized.
        /// </summary>
        private static string ParseLinkOptions(List<string> args, TwOrderedMatch match, string linkKind, ref int imageScale)
        {
            int startIndex = 2; //Skip the link and the text/image.

            if (args.Count > startIndex && int.TryParse(args[startIndex], out var scale))
            {
                imageScale = scale;
                startIndex++;
            }

            var attributes = new System.Text.StringBuilder();
            bool hasTarget = false;

            for (int i = startIndex; i < args.Count; i++)
            {
                var arg = args[i];

                string argTag = "target:";
                if (arg.StartsWith(argTag, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (hasTarget)
                    {
                        throw new Exception($"Invalid {linkKind} link syntax: \"{match.Value}\", target specified more than once.");
                    }
                    hasTarget = true;

                    //Accept both "blank" and "_blank", and only allow characters that are valid in a browsing context name.
                    var target = arg.Substring(argTag.Length).Trim().TrimStart('_');
                    if (target.Length == 0 || !target.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                    {
                        throw new Exception($"Invalid {linkKind} link syntax: \"{match.Value}\", invalid target \"{arg}\".");
                    }
                    attributes.Append($" target=\"_{target}\" rel=\"noopener noreferrer\"");
                    continue;
                }

                throw new Exception($"Invalid {linkKind} link syntax: \"{match.Value}\", unknown argument \"{arg}\".");
            }

            return attributes.ToString();
        }

        /// <summary>
        /// Handles an internal link. Internal links are links from one wiki page to another.
        /// They can also include optional link text or an image, for example: [[PageName|Link Text]] or [[PageName|image:http://example.com/image.png]].
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default internal link handler",
            "Handles an internal link. Internal links are links from one wiki page to another.",
            precedence: 60, isLitePermissiable: true)]
        [TwPluginRegularExpression(@"(\[\[.+?\]\])")]
        public async Task<TwPluginResult> HandleInternalLinks(ITwEngineState state, TwOrderedMatch match)
        {
            /// <summary>
            /// Skips the namespace and returns just the page name part of the navigation.
            /// </summary>
            static string GetPageNamePart(string navigation)
            {
                var parts = navigation.Trim(':').Trim().Split("::");
                if (parts.Length > 1)
                {
                    return string.Join('_', parts.Skip(1));
                }
                return navigation.Trim(':');
            }

            string keyword = match.Value.Substring(2, match.Value.Length - 4);
            var args = ParsedFunction.ParseArgumentsAddParenthesis(keyword);
            string pageName;
            string text;
            string? image = null;
            int imageScale = 100;
            string hrefArgs = string.Empty;

            if (args.Count == 1)
            {
                //Page navigation only.
                text = GetPageNamePart(args[0]); //Text will be page name since we have an image.
                pageName = args[0];
            }
            else if (args.Count >= 2)
            {
                //Page navigation and explicit text (possibly image).
                pageName = args[0];

                string imageTag = "image:";
                if (args[1].StartsWith(imageTag, StringComparison.InvariantCultureIgnoreCase))
                {
                    image = args[1].Substring(imageTag.Length).Trim();
                    text = GetPageNamePart(args[0]); //Text will be page name since we have an image.
                }
                else
                {
                    text = args[1]; //Explicit text.
                }

                hrefArgs = ParseLinkOptions(args, match, "internal", ref imageScale);
            }
            else
            {
                throw new Exception($"Invalid internal link syntax: \"{match}\".");
            }

            //"#Section" links to a heading of this page, "Page#Section" to a heading of another page.
            var fragment = string.Empty;
            int hashIndex = pageName.IndexOf('#');
            if (hashIndex >= 0)
            {
                var section = pageName.Substring(hashIndex + 1).Trim();
                if (section.Length == 0)
                {
                    throw new Exception($"Invalid internal link syntax: \"{match.Value}\", the section name is missing.");
                }

                fragment = "#" + SectionAnchor(section);
                pageName = pageName.Substring(0, hashIndex).Trim();

                if (args.Count == 1)
                {
                    text = pageName.Length == 0 ? section : GetPageNamePart(pageName);
                }

                if (pageName.Length == 0)
                {
                    if (image != null)
                    {
                        throw new Exception($"Invalid internal link syntax: \"{match.Value}\", a link to a section of this page cannot be an image.");
                    }

                    return new TwPluginResult($"<a href=\"{fragment}\"{hrefArgs}>{text}</a>")
                    {
                        Instructions = [TwResultInstruction.DisallowNestedProcessing]
                    };
                }
            }

            //This has to be checked before the colons are trimmed off of the page name.
            bool isExplicitRootNamespace = pageName.Trim().StartsWith("::");

            pageName = pageName.Trim(':');
            var pageNavigation = new TwNamespaceNavigation(pageName);

            if (isExplicitRootNamespace)
            {
                //The user explicitly specified the root (unnamed) namespace. 
            }
            else if (string.IsNullOrEmpty(pageNavigation.Namespace))
            {
                //No namespace was specified, use the current page namespace.
                pageNavigation.Namespace = state.Page?.Namespace ?? string.Empty;
            }
            else
            {
                //Use the namespace that the user explicitly specified.
            }
            state.OutgoingLinks.Add(new TwPageReference(pageName, pageNavigation.Canonical));

            var page = await state.Engine.DatabaseManager.PageRepository.GetPageRevisionByNavigation(pageNavigation);
            if (page == null)
            {
                if (state.Session != null && await state.Session.HoldsPermission(pageNavigation.Canonical, TwPermission.Create))
                {
                    if (image != null)
                    {
                        string href;

                        if (image.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase)
                            || image.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase))
                        {
                            //The image is external.
                            href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/Page/Create?Name={pageName}\"{hrefArgs}><img src=\"{image}\" /></a>";
                        }
                        else if (image.Contains('/'))
                        {
                            //The image is located on another page.
                            href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/Page/Create?Name={pageName}\"{hrefArgs}><img src=\"{state.Engine.WikiConfiguration.BasePath}/Page/Image/{image}?Scale={imageScale}\" /></a>";
                        }
                        else
                        {
                            //The image is located on this page, but this page does not exist.
                            throw new Exception("Invalid link image was specified.");
                        }

                        return new TwPluginResult(href)
                        {
                            Instructions = [TwResultInstruction.DisallowNestedProcessing]
                        };
                    }
                    else if (text != null)
                    {
                        var href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/Page/Create?Name={pageName}\"{hrefArgs}>{text}</a>"
                            + "<font color=\"#cc0000\" size=\"2\">?</font>";

                        return new TwPluginResult(href)
                        {
                            Instructions = [TwResultInstruction.DisallowNestedProcessing]
                        };
                    }
                    else
                    {
                        throw new Exception("No link or image was specified.");
                    }
                }
                else
                {
                    //The page does not exist and the user does not have permission to create it.

                    if (image != null)
                    {
                        string mockHref;

                        if (image.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase)
                            || image.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase))
                        {
                            //The image is external.
                            mockHref = $"<img src=\"{image}\" />";
                        }
                        else if (image.Contains('/'))
                        {
                            //The image is located on another page.
                            mockHref = $"<img src=\"{state.Engine.WikiConfiguration.BasePath}/Page/Image/{image}?Scale={imageScale}\" />";
                        }
                        else
                        {
                            //The image is located on this page, but this page does not exist.
                            throw new Exception("Invalid link image was specified.");
                        }

                        return new TwPluginResult(mockHref)
                        {
                            Instructions = [TwResultInstruction.DisallowNestedProcessing]
                        };
                    }
                    else if (text != null)
                    {
                        return new TwPluginResult(text)
                        {
                            Instructions = [TwResultInstruction.DisallowNestedProcessing]
                        };
                    }
                    else
                    {
                        throw new Exception("No link or image was specified.");
                    }
                }
            }
            else
            {
                string href;

                if (image != null)
                {
                    if (image.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase)
                        || image.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase))
                    {
                        //The image is external.
                        href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/{page.Navigation}{fragment}\"{hrefArgs}><img src=\"{image}\" /></a>";
                    }
                    else if (image.Contains('/'))
                    {
                        //The image is located on another page.
                        href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/{page.Navigation}{fragment}\"{hrefArgs}><img src=\"{state.Engine.WikiConfiguration.BasePath}/Page/Image/{image}?Scale={imageScale}\" /></a>";
                    }
                    else if (state.Page != null)
                    {
                        //The image is located on this page.
                        href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/{page.Navigation}{fragment}\"{hrefArgs}><img src=\"{state.Engine.WikiConfiguration.BasePath}/Page/Image/{state.Page.Navigation}/{image}?Scale={imageScale}\" /></a>";
                    }
                    else
                    {
                        throw new Exception("Invalid link image was specified.");
                    }
                }
                else
                {
                    //Just a plain ol' internal page link.
                    href = $"<a href=\"{state.Engine.WikiConfiguration.BasePath}/{page.Navigation}{fragment}\"{hrefArgs}>{text}</a>";
                }

                return new TwPluginResult(href)
                {
                    Instructions = [TwResultInstruction.DisallowNestedProcessing]
                };
            }
        }

        /// <summary>
        /// Handles basic markup instructions like bold, italic, underline, etc.
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default markup handler",
            "Handles basic markup instructions like bold, italic, underline, etc.",
            precedence: 70, isLitePermissiable: true)]
        [TwPluginRegularExpression(@"\~\~(.*?)\~\~")]
        [TwPluginRegularExpression(@"\*\*(.*?)\*\*")]
        [TwPluginRegularExpression(@"__(.*?)__")]
        [TwPluginRegularExpression(@"\/\/(.*?)\/\/")]
        [TwPluginRegularExpression(@"\!\!(.*?)\!\!")]
        public async Task<TwPluginResult> HandleMarkup(ITwEngineState state, TwOrderedMatch match)
        {
            char sequence = match.Value[0];
            string body = match.Value.Substring(2, match.Value.Length - 4);

            switch (sequence)
            {
                case '~': return new TwPluginResult($"<strike>{body}</strike>");
                case '*': return new TwPluginResult($"<strong>{body}</strong>");
                case '_': return new TwPluginResult($"<u>{body}</u>");
                case '/': return new TwPluginResult($"<i>{body}</i>");
                case '!': return new TwPluginResult($"<mark>{body}</mark>");
                default:
                    break;
            }

            return new TwPluginResult() { Instructions = [TwResultInstruction.Skip] };
        }

        /// <summary>
        /// Handles wiki emojis. Emojis are specified with a shortcut wrapped in double percent signs, for example: %%smile%%.
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default emoji handler",
            "Handles wiki emojis. Emojis are specified with a shortcut wrapped in double percent signs, for example: %%smile%%.",
            precedence: 80, isLitePermissiable: true)]
        [TwPluginRegularExpression(@"(\%\%.+?\%\%)")]
        public async Task<TwPluginResult> HandleEmojis(ITwEngineState state, TwOrderedMatch match)
        {
            string key = match.Value.Trim().ToLowerInvariant().Trim('%');
            int scale = 100;

            var parts = key.Split(',');
            if (parts.Length > 1)
            {
                key = parts[0]; //Image key;
                scale = int.Parse(parts[1]); //Image scale.
            }

            key = $"%%{key}%%";

            var emoji = state.Engine.WikiConfiguration.Emojis.FirstOrDefault(o => o.Shortcut == key);

            if (state.Engine.WikiConfiguration.Emojis.Exists(o => o.Shortcut == key))
            {
                if (scale != 100 && scale > 0 && scale <= 500)
                {
                    var emojiImage = $"<img src=\"{state.Engine.WikiConfiguration.BasePath}/file/Emoji/{key.Trim('%')}?Scale={scale}\" alt=\"{emoji?.Name}\" />";

                    return new TwPluginResult(emojiImage);
                }
                else
                {
                    var emojiImage = $"<img src=\"{state.Engine.WikiConfiguration.BasePath}/file/Emoji/{key.Trim('%')}\" alt=\"{emoji?.Name}\" />";

                    return new TwPluginResult(emojiImage);
                }
            }
            else
            {
                return new TwPluginResult(key) { Instructions = [TwResultInstruction.DisallowNestedProcessing] };
            }
        }

        /// <summary>
        /// Handles upsize markup. Upsize markup is used to create headings that are not included in the table of contents.
        /// They are specified with two or more carets followed by the heading text, for example: ^^Heading
        /// </summary>
        /// <param name="state">Reference to the wiki state object</param>
        /// <param name="match">The matched string from the regular expression</param>
        [TwMarkupPluginHandler("Default upsize handler",
            "Handles upsize markup. Upsize markup is used to create headings that are not included in the table of contents.",
            precedence: 90)]
        [TwPluginRegularExpression(@"\^{2,}.*", multiline: true)]
        public async Task<TwPluginResult> HandleUpsize(ITwEngineState state, TwOrderedMatch match)
        {
            int headingMarkers = 0;
            foreach (char c in match.Value)
            {
                if (c != '^')
                {
                    break;
                }
                headingMarkers++;
            }
            if (headingMarkers >= 2)
            {
                string value = match.Value.Substring(headingMarkers).Trim();
                double fontSize = 2.2 - (7 - headingMarkers) * 0.2;
                string markup = FormattableString.Invariant($"<span class=\"mb-0\" style=\"font-size: {fontSize:F1}rem;\">{value}</span>\r\n");
                return new TwPluginResult(markup);
            }

            return new TwPluginResult() { Instructions = [TwResultInstruction.Skip] };
        }
    }
}
