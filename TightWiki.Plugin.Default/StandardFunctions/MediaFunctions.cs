using NTDLS.Helpers;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using TightWiki.Plugin.Attributes;
using TightWiki.Plugin.Attributes.Functions;
using TightWiki.Plugin.Engine;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Library;
using TightWiki.Plugin.Models;

namespace TightWiki.Plugin.Default.StandardFunctions
{
    [TwPlugin("Files, Media & Assets", "Built-in standard functions.")]
    public class MediaFunctions
    {
        [TwStandardFunctionPlugin("Attachments", "Creates a list of all attachments for a page.")]
        public async Task<TwPluginResult> Attachments(ITwEngineState state,
            TwListStyle styleName = TwListStyle.Full, int pageSize = 5, bool pageSelector = true, string? pageName = null)
        {
            string refTag = state.GetNextTagMarker("Attachments");

            int pageNumber = int.Parse(state.QueryString[refTag].ToString().DefaultWhenNullOrEmpty("1"));

            var navigation = TwNamespaceNavigation.CleanAndValidate(pageName ?? state.Page.Navigation);
            var attachments = await state.Engine.DatabaseManager.PageRepository.GetPageFilesInfoByPageNavigationAndPageRevisionPaged(navigation, pageNumber, pageSize, state.Revision);
            var html = new StringBuilder();
            html.Append($"<div id=\"{refTag}\"></div>");

            if (attachments.Count > 0)
            {
                html.Append("<ul>");
                foreach (var file in attachments)
                {
                    if (state.Revision != null)
                    {
                        html.Append($"<li><a href=\"{state.Engine.WikiConfiguration.BasePath}/Page/Binary/{state.Page.Navigation}/{file.FileNavigation}/{state.Revision}\">{file.Name}</a>");
                    }
                    else
                    {
                        html.Append($"<li><a href=\"{state.Engine.WikiConfiguration.BasePath}/Page/Binary/{state.Page.Navigation}/{file.FileNavigation}\">{file.Name} </a>");
                    }

                    if (styleName == TwListStyle.Full)
                    {
                        html.Append($" - ({file.FriendlySize})");
                    }

                    html.Append("</li>");
                }
                html.Append("</ul>");

                if (pageSelector && attachments.Count > 0 && attachments.First().PaginationPageCount > 1)
                {
                    html.Append(TwPageSelectorGenerator.Generate(state.QueryString, attachments.First().PaginationPageCount, refTag, localizer: state.Localizer));
                }
            }

            return new TwPluginResult(html.ToString());
        }

        [TwStandardFunctionPlugin("AttachmentGallery", "Displays a gallery of the images attached to a page, optionally only those whose names match a mask.")]
        public async Task<TwPluginResult> AttachmentGallery(ITwEngineState state,
            string[]? masks = null, int size = 200, bool showNames = true, string? pageName = null)
        {
            var (navigation, revision, images) = await GetAttachedImages(state, masks, pageName);

            if (images.Count == 0)
            {
                return NoImages(state);
            }

            return RenderGallery(images.Select(o => (ImageUrl(state, navigation, o.FileNavigation, revision), Describe(o))).ToList(), size, showNames);
        }

        [TwStandardFunctionPlugin("AttachmentCarousel", "Displays a carousel of the images attached to a page, optionally only those whose names match a mask.")]
        public async Task<TwPluginResult> AttachmentCarousel(ITwEngineState state,
            string[]? masks = null, int height = 400, bool showNames = true, string? pageName = null, bool auto = false)
        {
            var (navigation, revision, images) = await GetAttachedImages(state, masks, pageName);

            if (images.Count == 0)
            {
                return NoImages(state);
            }

            return RenderCarousel(state, images.Select(o => (ImageUrl(state, navigation, o.FileNavigation, revision), Describe(o))).ToList(), height, showNames, auto);
        }

        [TwScopeFunctionPlugin("Gallery", "Displays a gallery of the images named in its body, one per line.")]
        public async Task<TwPluginResult> Gallery(ITwEngineState state, string scopeBody,
            int size = 200, bool showNames = true)
        {
            var images = await GetNamedImages(state, scopeBody);
            return images.Count == 0 ? NoImages(state) : RenderGallery(images, size, showNames);
        }

        [TwScopeFunctionPlugin("Carousel", "Displays a carousel of the images named in its body, one per line.")]
        public async Task<TwPluginResult> Carousel(ITwEngineState state, string scopeBody,
            int height = 400, bool showNames = true, bool auto = false)
        {
            var images = await GetNamedImages(state, scopeBody);
            return images.Count == 0 ? NoImages(state) : RenderCarousel(state, images, height, showNames, auto);
        }

        [TwScopeFunctionPlugin("Compare", "Lays one image over another with a divider that can be dragged, to compare the two.")]
        public async Task<TwPluginResult> Compare(ITwEngineState state, string scopeBody,
            bool showNames = true, int? width = null)
        {
            var images = await GetNamedImages(state, scopeBody);
            if (images.Count != 2)
            {
                throw new Exception("Compare needs two images, one per line");
            }

            var before = WebUtility.HtmlEncode(images[0].Description);
            var after = WebUtility.HtmlEncode(images[1].Description);

            var html = new StringBuilder($"<div class=\"tw-compare\"{(width > 0 ? $" style=\"width: {width}px\"" : string.Empty)}>");
            html.Append($"<img class=\"tw-compare-after\" src=\"{images[1].Link}\" alt=\"{after}\" />");
            html.Append($"<img class=\"tw-compare-before\" src=\"{images[0].Link}\" alt=\"{before}\" />");
            if (showNames)
            {
                html.Append($"<span class=\"tw-compare-label tw-compare-label-before\">{before}</span>");
                html.Append($"<span class=\"tw-compare-label tw-compare-label-after\">{after}</span>");
            }
            html.Append("<input type=\"range\" min=\"0\" max=\"100\" value=\"50\" aria-label=\"Comparison divider\" /></div>");

            return AsWritten(html.ToString());
        }

        [TwScopeFunctionPlugin("Tiles", "Shows a grid of clickable tiles, one \"image | title | text | link\" per line.")]
        public async Task<TwPluginResult> Tiles(ITwEngineState state, string scopeBody,
            int size = 220)
        {
            var html = new StringBuilder($"<div class=\"tw-tiles\" style=\"--tw-tile-size: {Math.Clamp(size, 120, 600)}px\">");

            foreach (var line in scopeBody.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var fields = ScopeFunctions.LayoutFunctions.SplitFields(line);
                string Field(int index) => index < fields.Length ? fields[index] : string.Empty;

                var image = AsTyped(state, Field(0));
                var link = AsTyped(state, Field(3));

                var tag = link.Length > 0 ? "a" : "div";
                html.Append($"<{tag} class=\"tw-tile\"{(link.Length > 0 ? $" href=\"{WebUtility.HtmlEncode(LinkUrl(state, link))}\"" : string.Empty)}>");
                if (image.Length > 0)
                {
                    html.Append($"<img src=\"{WebUtility.HtmlEncode(await ImageSource(state, image))}\" alt=\"\" loading=\"lazy\" />");
                }
                if (Field(1).Length > 0) html.Append($"<span class=\"tw-tile-title\">{Field(1)}</span>");
                if (Field(2).Length > 0) html.Append($"<span class=\"tw-tile-text\">{Field(2)}</span>");
                html.Append($"</{tag}>");
            }

            html.Append("</div>");
            return AsWritten(html.ToString());
        }

        [TwScopeFunctionPlugin("Hero", "A wide banner image with a title, the block's text and an optional button over it.")]
        public async Task<TwPluginResult> Hero(ITwEngineState state, string scopeBody,
            string name, string? titleText = null, string? buttonText = null, string? link = null, int height = 320)
        {
            var source = WebUtility.HtmlEncode(await ImageSource(state, AsTyped(state, name)));

            var html = new StringBuilder($"<div class=\"tw-hero\" style=\"min-height: {Math.Clamp(height, 150, 900)}px\">");
            html.Append($"<img src=\"{source}\" alt=\"\" /><div class=\"tw-hero-content\">");
            if (!string.IsNullOrEmpty(titleText)) html.Append($"<div class=\"tw-hero-title\">{titleText}</div>");
            if (scopeBody.Length > 0) html.Append($"<div class=\"tw-hero-text\">{scopeBody.Replace("\n", "<br />")}</div>");

            var target = AsTyped(state, link ?? string.Empty);
            if (!string.IsNullOrEmpty(buttonText) && target.Length > 0)
            {
                html.Append($"<a class=\"btn btn-primary btn-lg\" href=\"{WebUtility.HtmlEncode(LinkUrl(state, target))}\">{buttonText}</a>");
            }

            html.Append("</div></div>");
            return AsWritten(html.ToString());
        }

        /// <summary>
        /// The text of a file or page name as the author typed it, with any literals swapped back in.
        /// </summary>
        private static string AsTyped(ITwEngineState state, string value)
        {
            var text = new TwString(value);
            state.SwapInStoredMatches(text, true);
            return text.ToString().Trim().Trim('"').Trim();
        }

        private static bool IsWebAddress(string value)
            => value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// A link is a web address or the name of a wiki page.
        /// </summary>
        private static string LinkUrl(ITwEngineState state, string link)
            => IsWebAddress(link) ? link : $"{state.Engine.WikiConfiguration.BasePath}/{TwNavigation.Clean(link)}";

        /// <summary>
        /// An image is a web address or an attached image, named as for ##Image.
        /// </summary>
        private static async Task<string> ImageSource(ITwEngineState state, string name)
        {
            if (IsWebAddress(name))
            {
                return name;
            }

            var attachment = await ResolveAttachment(state, name);
            if (attachment.Info == null || !attachment.Info.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception($"Image not found [{name}]");
            }

            return ImageUrl(state, attachment.PageNavigation, attachment.FileNavigation, attachment.PageRevision);
        }

        /// <summary>
        /// The images named in the body of a scope function, one per line and in that order. Each is named as for
        ///  ##Image: "file.png" on this page, or "Page Name/file.png" on another page.
        /// </summary>
        private static async Task<List<(string Link, string Description)>> GetNamedImages(ITwEngineState state, string scopeBody)
        {
            var body = new TwString(scopeBody);
            state.SwapInStoredMatches(body, true);
            state.SwapInLineBreaks(body, "\n");

            var images = new List<(string Link, string Description)>();
            var notImages = new List<string>();

            foreach (var line in body.ToString().Split('\n'))
            {
                var name = line.Trim().Trim('"').Trim();
                if (name.Length == 0)
                {
                    continue;
                }

                var attachment = await ResolveAttachment(state, name);
                if (attachment.Info == null || !attachment.Info.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                {
                    notImages.Add(name);
                    continue;
                }

                images.Add((ImageUrl(state, attachment.PageNavigation, attachment.FileNavigation, attachment.PageRevision), Describe(attachment.Info)));
            }

            if (notImages.Count > 0)
            {
                throw new Exception($"Image not found [{string.Join(", ", notImages)}]");
            }

            return images;
        }

        private static string ImageUrl(ITwEngineState state, string pageNavigation, string fileNavigation, int? pageRevision)
            => $"{state.Engine.WikiConfiguration.BasePath}/Page/Image/{pageNavigation}/{fileNavigation}"
            + (pageRevision != null ? $"/{pageRevision}" : string.Empty);

        private static TwPluginResult RenderGallery(List<(string Link, string Description)> images, int size, bool showNames)
        {
            size = Math.Clamp(size, 80, 600);

            var html = new StringBuilder($"<div class=\"tw-gallery\" style=\"--tw-gallery-size: {size}px\">");
            foreach (var (link, description) in images)
            {
                var name = WebUtility.HtmlEncode(description);

                //The thumbnails are twice the size of their boxes so they stay sharp on high density screens.
                html.Append($"<figure class=\"tw-gallery-item\"><a href=\"{WebUtility.HtmlEncode(link)}\" target=\"_blank\" title=\"{name}\">"
                    + $"<img src=\"{WebUtility.HtmlEncode($"{link}?MaxWidth={size * 2}")}\" alt=\"{name}\" loading=\"lazy\" /></a>");
                if (showNames)
                {
                    html.Append($"<figcaption>{name}</figcaption>");
                }
                html.Append("</figure>");
            }
            html.Append("</div>");

            return AsWritten(html.ToString());
        }

        private static TwPluginResult RenderCarousel(ITwEngineState state, List<(string Link, string Description)> images, int height, bool showNames, bool auto)
        {
            var id = state.GetNextTagMarker("Carousel");
            var slides = new StringBuilder();
            var thumbnails = new StringBuilder();

            for (int i = 0; i < images.Count; i++)
            {
                var link = images[i].Link;
                var name = WebUtility.HtmlEncode(images[i].Description);
                var active = i == 0 ? " active" : string.Empty;

                slides.Append($"<div class=\"carousel-item{active}\"><a href=\"{WebUtility.HtmlEncode(link)}\" target=\"_blank\">"
                    + $"<img src=\"{WebUtility.HtmlEncode($"{link}?MaxWidth=1600")}\" alt=\"{name}\" loading=\"lazy\" /></a>");
                if (showNames)
                {
                    slides.Append($"<div class=\"tw-carousel-name\">{name}</div>");
                }
                slides.Append("</div>");

                thumbnails.Append($"<button type=\"button\" class=\"{active.Trim()}\" data-bs-target=\"#{id}\" data-bs-slide-to=\"{i}\""
                    + $" title=\"{name}\" aria-label=\"{name}\"><img src=\"{WebUtility.HtmlEncode($"{link}?MaxWidth=200")}\" alt=\"\" loading=\"lazy\" /></button>");
            }

            height = Math.Clamp(height, 150, 900);

            //Bootstrap starts cycling when the page loads, and pauses while the pointer is over the carousel.
            var ride = auto && images.Count > 1 ? " data-bs-ride=\"carousel\"" : string.Empty;

            var html = new StringBuilder($"<div id=\"{id}\" class=\"carousel slide tw-carousel\"{ride} tabindex=\"0\" style=\"--tw-carousel-height: {height}px\">");
            html.Append($"<div class=\"tw-carousel-stage\"><div class=\"carousel-inner\">{slides}</div>");
            if (images.Count > 1)
            {
                var previous = WebUtility.HtmlEncode(state.Localizer["Previous"].Value);
                var next = WebUtility.HtmlEncode(state.Localizer["Next"].Value);

                html.Append($"<button class=\"carousel-control-prev\" type=\"button\" data-bs-target=\"#{id}\" data-bs-slide=\"prev\">"
                    + $"<span class=\"carousel-control-prev-icon\" aria-hidden=\"true\"></span><span class=\"visually-hidden\">{previous}</span></button>"
                    + $"<button class=\"carousel-control-next\" type=\"button\" data-bs-target=\"#{id}\" data-bs-slide=\"next\">"
                    + $"<span class=\"carousel-control-next-icon\" aria-hidden=\"true\"></span><span class=\"visually-hidden\">{next}</span></button>");
            }
            html.Append("</div>");

            //The thumbnails are the carousel's indicators, so the one of the image that is shown stays highlighted.
            if (images.Count > 1)
            {
                html.Append($"<div class=\"carousel-indicators\">{thumbnails}</div>");
            }
            html.Append("</div>");

            return AsWritten(html.ToString());
        }

        /// <summary>
        /// The images attached to a page whose names match any of the masks, or all of its images when there are no masks.
        /// </summary>
        /// <returns>Also the page the images are on, and the revision of it they were read from (null for the current one).</returns>
        private static async Task<(string Navigation, int? Revision, List<TwPageFileAttachmentInfo> Images)> GetAttachedImages(
            ITwEngineState state, string[]? masks, string? pageName)
        {
            var navigation = TwNamespaceNavigation.CleanAndValidate(pageName ?? state.Page.Navigation);
            //Files on this page are versioned with it, files on another page are always that page's current ones.
            var revision = pageName == null ? state.Revision : null;

            var attachments = await state.Engine.DatabaseManager.PageRepository
                .GetPageFilesInfoByPageNavigationAndPageRevisionPaged(navigation, 1, int.MaxValue, revision);

            var patterns = (masks ?? []).Where(o => !string.IsNullOrWhiteSpace(o)).Select(MaskToRegex).ToList();
            var images = attachments
                .Where(o => o.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                .Where(o => patterns.Count == 0 || patterns.Any(p => p.IsMatch(o.Name)))
                .ToList();

            return (navigation, revision, images);
        }

        /// <summary>
        /// The text shown with an image: its caption, or its file name if it has none.
        /// </summary>
        private static string Describe(TwPageFileAttachmentInfo image)
            => string.IsNullOrWhiteSpace(image.Caption) ? image.Name : image.Caption;

        /// <summary>
        /// A result that is shown as it is. File names and captions can contain characters that would otherwise be
        ///  taken for wiki markup.
        /// </summary>
        private static TwPluginResult AsWritten(string html)
            => new(html) { Instructions = [TwResultInstruction.DisallowNestedProcessing] };

        private static TwPluginResult NoImages(ITwEngineState state)
        {
            return AsWritten($"<div class=\"text-muted fst-italic\">{WebUtility.HtmlEncode(state.Localizer["No images found."].Value)}</div>");
        }

        /// <summary>
        /// Converts a file name mask, where * is any run of characters and ? is any one character, into a regular expression.
        /// </summary>
        private static Regex MaskToRegex(string mask)
            => new("^" + Regex.Escape(mask.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

        [TwStandardFunctionPlugin("Image", "Displays an image that is attached to the page.", isLitePermissiable: true)]
        public async Task<TwPluginResult> Image(ITwEngineState state,
            string name, int? scale = null, string? altText = null, string? @class = null, int? maxWidth = null)
        {
            altText ??= name;
            var classAttribute = $"class=\"{WebUtility.HtmlEncode(@class ?? "img-fluid")}\"";

            if (name.StartsWith("http://", StringComparison.InvariantCultureIgnoreCase)
                || name.StartsWith("https://", StringComparison.InvariantCultureIgnoreCase))
            {
                var url = WebUtility.HtmlEncode(name);
                return new TwPluginResult($"<a href=\"{url}\" target=\"_blank\"><img src=\"{url}\" border=\"0\" alt=\"{WebUtility.HtmlEncode(altText)}\" {classAttribute} /></a>");
            }

            //An image that is not found still gets its tag, so the page shows where it belongs.
            var attachment = await ResolveAttachment(state, name);
            var link = $"{state.Engine.WikiConfiguration.BasePath}/Page/Image/{attachment.PageNavigation}/{attachment.FileNavigation}"
                + (attachment.PageRevision != null ? $"/{attachment.PageRevision}" : string.Empty);

            var queryParams = new List<string>();
            if (scale != null && scale != 100) queryParams.Add($"Scale={scale}");
            if (maxWidth != null) queryParams.Add($"MaxWidth={maxWidth}");
            var source = queryParams.Count > 0 ? $"{link}?{string.Join('&', queryParams)}" : link;

            return new TwPluginResult($"<a href=\"{WebUtility.HtmlEncode(link)}\" target=\"_blank\"><img src=\"{WebUtility.HtmlEncode(source)}\" border=\"0\" alt=\"{WebUtility.HtmlEncode(altText)}\" {classAttribute} /></a>");
        }

        /// <summary>
        /// Where an attachment named in a function is, and its details if it exists.
        /// </summary>
        /// <param name="PageRevision">The revision of the page to read it from, null for the current revision.</param>
        private record ResolvedAttachment(string PageNavigation, string FileNavigation, int? PageRevision, TwPageFileAttachmentInfo? Info);

        /// <summary>
        /// Finds an attachment named in a function: "file.png" on this page, or "Page Name/file.png" on another page.
        /// For another page named without a namespace, when the file is not found there it is also looked for on the page
        ///  of that name in this page's namespace, so pages in a namespace can refer to each other by their short names.
        /// </summary>
        private static async Task<ResolvedAttachment> ResolveAttachment(ITwEngineState state, string name)
        {
            var repository = state.Engine.DatabaseManager.PageRepository;

            int slashIndex = name.IndexOf('/');
            if (slashIndex < 0)
            {
                //Files on this page are versioned with it.
                var fileNavigation = TwNamespaceNavigation.CleanAndValidate(name);
                var info = await repository.GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation(state.Page.Navigation, fileNavigation, state.Revision);
                return new ResolvedAttachment(state.Page.Navigation, fileNavigation, state.Revision, info);
            }

            var pageName = name.Substring(0, slashIndex);
            var foreignFileNavigation = TwNamespaceNavigation.CleanAndValidate(name.Substring(slashIndex + 1));

            //Files on other pages are not versioned with this page, so they are always that page's current revision.
            var pageNavigation = TwNamespaceNavigation.CleanAndValidate(pageName);
            var foreignInfo = await repository.GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation(pageNavigation, foreignFileNavigation, null);

            if (foreignInfo == null && !pageName.Contains("::") && !string.IsNullOrWhiteSpace(state.Page.Namespace))
            {
                var namespacedNavigation = TwNamespaceNavigation.CleanAndValidate($"{state.Page.Namespace} :: {pageName}");
                var namespacedInfo = await repository.GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation(namespacedNavigation, foreignFileNavigation, null);
                if (namespacedInfo != null)
                {
                    return new ResolvedAttachment(namespacedNavigation, foreignFileNavigation, null, namespacedInfo);
                }
            }

            return new ResolvedAttachment(pageNavigation, foreignFileNavigation, null, foreignInfo);
        }

        /// <summary>
        /// Video formats that browsers can play. Others (.avi, .wmv, .mkv) are offered as a download.
        /// </summary>
        private static readonly HashSet<string> PlayableVideoTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "video/mp4", "video/webm", "video/ogg", "video/quicktime"
        };

        /// <summary>
        /// QuickTime (.mov) is the MP4 container's predecessor, and phones and cameras record H.264 in it. Browsers that
        ///  do not claim QuickTime support still play those files when told they are MP4, but not every .mov uses a codec
        ///  the browser has (such as HEVC on some systems), so these also get a download link under the player.
        /// </summary>
        private static string PlayerSourceType(string contentType)
            => contentType.Equals("video/quicktime", StringComparison.OrdinalIgnoreCase) ? "video/mp4" : contentType;

        /// <summary>
        /// Audio formats that browsers can play.
        /// </summary>
        private static readonly HashSet<string> PlayableAudioTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "audio/mpeg", "audio/mp3", "audio/mp4", "audio/x-m4a", "audio/aac", "audio/ogg", "application/ogg",
            "audio/wav", "audio/x-wav", "audio/wave", "audio/vnd.wave", "audio/webm", "audio/flac", "audio/x-flac"
        };

        /// <summary>
        /// The address of the player for a link to a YouTube or Vimeo video, or null if the text is not such a link.
        /// </summary>
        private static string? EmbeddedPlayerUrl(string link, bool loop, bool muted, bool autoplay)
        {
            if (!Uri.TryCreate(link.Contains("://") ? link : $"https://{link}", UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return null;
            }

            var host = uri.Host.ToLowerInvariant();
            if (host.StartsWith("www.") || host.StartsWith("m."))
            {
                host = host.Substring(host.IndexOf('.') + 1);
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(o => o.Split('=', 2))
                .GroupBy(o => o[0])
                .ToDictionary(o => o.Key, o => o.First().Length > 1 ? o.First()[1] : string.Empty);

            var parameters = new List<string>();
            //Browsers only start playing by themselves when the sound is off.
            if (autoplay) parameters.Add("autoplay=1");

            if (host is "youtu.be" or "youtube.com" or "youtube-nocookie.com")
            {
                var id = host == "youtu.be" ? segments.FirstOrDefault()
                    : segments is ["embed" or "shorts" or "live", var fromPath, ..] ? fromPath
                    : segments is ["watch"] ? query.GetValueOrDefault("v")
                    : null;
                if (id == null || !Regex.IsMatch(id, "^[A-Za-z0-9_-]{6,20}$"))
                {
                    return null;
                }

                if (autoplay || muted) parameters.Add("mute=1");
                //YouTube only repeats a single video when it is also given as a playlist.
                if (loop) parameters.Add($"loop=1&playlist={id}");

                //Links to a moment in a video have the time as "90" or "90s".
                var start = (query.GetValueOrDefault("t") ?? query.GetValueOrDefault("start"))?.TrimEnd('s');
                if (int.TryParse(start, out var seconds) && seconds > 0) parameters.Add($"start={seconds}");

                //The privacy enhanced player does not set cookies until the video is played.
                return $"https://www.youtube-nocookie.com/embed/{id}" + (parameters.Count > 0 ? $"?{string.Join('&', parameters)}" : string.Empty);
            }

            if (host is "vimeo.com" or "player.vimeo.com")
            {
                var path = segments is ["video", ..] ? segments[1..] : segments;
                if (path.Length == 0 || !Regex.IsMatch(path[0], "^[0-9]+$"))
                {
                    return null;
                }

                //Unlisted videos are only shown with their key, which follows the number or is the "h" parameter.
                var key = path.Length > 1 ? path[1] : query.GetValueOrDefault("h");
                if (key != null && Regex.IsMatch(key, "^[A-Za-z0-9]+$")) parameters.Add($"h={key}");
                if (autoplay || muted) parameters.Add("muted=1");
                if (loop) parameters.Add("loop=1");

                return $"https://player.vimeo.com/video/{path[0]}" + (parameters.Count > 0 ? $"?{string.Join('&', parameters)}" : string.Empty);
            }

            return null;
        }

        private static string EmbeddedPlayer(string url, int? width)
            => $"<div class=\"tw-video-embed\"{(width > 0 ? $" style=\"max-width: {width}px\"" : string.Empty)}>"
            + $"<iframe src=\"{WebUtility.HtmlEncode(url)}\" title=\"Video\" loading=\"lazy\" referrerpolicy=\"strict-origin-when-cross-origin\""
            + " allow=\"autoplay; encrypted-media; fullscreen; picture-in-picture; web-share\" allowfullscreen></iframe></div>";

        [TwStandardFunctionPlugin("Video", "Plays a video that is attached to the page (MP4, MOV, WebM or Ogg) or a YouTube or Vimeo video. Other formats are shown as a download link.")]
        public async Task<TwPluginResult> Video(ITwEngineState state,
            string name, int? width = null, string? poster = null, bool loop = false, bool muted = false, bool autoplay = false)
        {
            var embed = EmbeddedPlayerUrl(name, loop, muted, autoplay);
            if (embed != null)
            {
                return new TwPluginResult(EmbeddedPlayer(embed, width));
            }

            var media = await ResolveMedia(state, name);
            if (media.Attachment == null)
            {
                throw new Exception($"File not found [{name}]");
            }

            if (!PlayableVideoTypes.Contains(media.Attachment.ContentType))
            {
                return new TwPluginResult(NotPlayable(state, media.Url, media.Attachment));
            }

            var attributes = new StringBuilder("controls preload=\"metadata\" playsinline class=\"img-fluid\"");
            if (width > 0) attributes.Append($" width=\"{width}\"");
            if (loop) attributes.Append(" loop");
            //Browsers only start playing by themselves when the sound is off.
            if (autoplay) attributes.Append(" autoplay muted");
            else if (muted) attributes.Append(" muted");

            if (!string.IsNullOrWhiteSpace(poster))
            {
                var posterMedia = await ResolveMedia(state, poster);
                if (posterMedia.Attachment != null)
                {
                    attributes.Append($" poster=\"{WebUtility.HtmlEncode(posterMedia.Url)}\"");
                }
            }

            var html = $"<video {attributes}>"
                + $"<source src=\"{WebUtility.HtmlEncode(media.Url)}\" type=\"{WebUtility.HtmlEncode(PlayerSourceType(media.Attachment.ContentType))}\" />"
                + DownloadLink(state, media.Url, media.Attachment)
                + "</video>";

            if (!PlayerSourceType(media.Attachment.ContentType).Equals(media.Attachment.ContentType, StringComparison.OrdinalIgnoreCase))
            {
                html += "<div class=\"small text-muted\">"
                    + WebUtility.HtmlEncode(state.Localizer["If the video does not play:"].Value)
                    + $" {DownloadLink(state, media.Url, media.Attachment)}</div>";
            }

            return new TwPluginResult(html);
        }

        [TwStandardFunctionPlugin("Audio", "Plays audio that is attached to the page (MP3, M4A, Ogg, WAV, WebM or FLAC). Other formats are shown as a download link.")]
        public async Task<TwPluginResult> Audio(ITwEngineState state, string name, bool loop = false)
        {
            var media = await ResolveMedia(state, name);
            if (media.Attachment == null)
            {
                throw new Exception($"File not found [{name}]");
            }

            if (!PlayableAudioTypes.Contains(media.Attachment.ContentType))
            {
                return new TwPluginResult(NotPlayable(state, media.Url, media.Attachment));
            }

            return new TwPluginResult(
                $"<audio controls preload=\"metadata\"{(loop ? " loop" : string.Empty)}>"
                + $"<source src=\"{WebUtility.HtmlEncode(media.Url)}\" type=\"{WebUtility.HtmlEncode(media.Attachment.ContentType)}\" />"
                + DownloadLink(state, media.Url, media.Attachment)
                + "</audio>");
        }

        /// <summary>
        /// Finds an attachment by name, either on this page or, written as "Page Name/file.mp4", on another page.
        /// Returns the URL that streams it (with seeking) and its details, which are null if it does not exist.
        /// </summary>
        private static async Task<(string Url, TwPageFileAttachmentInfo? Attachment)> ResolveMedia(ITwEngineState state, string name)
        {
            var attachment = await ResolveAttachment(state, name);
            return (BinaryUrl(state, attachment), attachment.Info);
        }

        /// <summary>
        /// The URL that sends an attachment's content, with range support so video can be seeked.
        /// </summary>
        private static string BinaryUrl(ITwEngineState state, ResolvedAttachment attachment)
            => $"{state.Engine.WikiConfiguration.BasePath}/Page/Binary/{attachment.PageNavigation}/{attachment.FileNavigation}"
            + (attachment.PageRevision != null ? $"/{attachment.PageRevision}" : string.Empty);

        private static string DownloadLink(ITwEngineState state, string url, TwPageFileAttachmentInfo attachment)
            => $"<a href=\"{WebUtility.HtmlEncode(url)}\">{WebUtility.HtmlEncode(string.Format(state.Localizer["Download {0}"].Value, attachment.Name))}</a>";

        private static string NotPlayable(ITwEngineState state, string url, TwPageFileAttachmentInfo attachment)
            => $"<div class=\"alert alert-secondary\" role=\"note\">"
            + WebUtility.HtmlEncode(state.Localizer["This file can not be played in the browser."].Value)
            + $" {DownloadLink(state, url, attachment)} ({WebUtility.HtmlEncode(attachment.FriendlySize)})</div>";

        [TwStandardFunctionPlugin("File", "Displays a file download link.")]
        public async Task<TwPluginResult> File(ITwEngineState state, string name, string? linkText = null, bool showSize = false)
        {
            var attachment = await ResolveAttachment(state, name);
            if (attachment.Info == null)
            {
                throw new Exception($"File not found [{name}]");
            }

            string text = linkText ?? name;
            if (showSize)
            {
                text += $" ({attachment.Info.FriendlySize})";
            }

            return new TwPluginResult($"<a href=\"{WebUtility.HtmlEncode(BinaryUrl(state, attachment))}\">{WebUtility.HtmlEncode(text)}</a>");
        }
    }
}
