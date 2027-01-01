using TightWiki.Plugin;
using TightWiki.Plugin.Models;

namespace TightWiki.Tests.Unit
{
    [Collection("Markup Tests")]
    public class MediaFunctionTests(TwEngineFixture fixture)
        : IClassFixture<TwEngineFixture>
    {
        private Task<string> CreatePageWithAttachments(params (string Name, string ContentType)[] files)
            => CreateNamedPageWithAttachments($"Media Test {Guid.NewGuid():N}", files);

        private async Task<string> CreateNamedPageWithAttachments(string pageName, params (string Name, string ContentType)[] files)
        {
            var repository = fixture.Artifacts.DatabaseManager.PageRepository;
            var userId = Guid.NewGuid();

            var pageId = await repository.UpsertPage(fixture.Artifacts.Engine, fixture.Artifacts.Localizer, new TwPage
            {
                Name = pageName,
                Navigation = TwNamespaceNavigation.CleanAndValidate(pageName),
                Body = "A media test page.",
                Description = string.Empty,
                CreatedByUserId = userId,
                ModifiedByUserId = userId,
                CreatedDate = DateTime.UtcNow,
                ModifiedDate = DateTime.UtcNow
            }, fixture.CreateWikiSession());

            foreach (var (name, contentType) in files)
            {
                await repository.UpsertPageFile(new TwPageFileAttachment
                {
                    PageId = pageId,
                    Name = name,
                    FileNavigation = TwNavigation.Clean(name),
                    ContentType = contentType,
                    Size = 3,
                    CreatedDate = DateTime.UtcNow,
                    Data = [1, 2, 3]
                }, userId);
            }

            return pageName;
        }

        [Fact]
        public async Task AttachmentGalleryShowsOnlyImagesThatMatchTheMasks()
        {
            var pageName = await CreatePageWithAttachments(("Screenshot 1.png", "image/png"), ("screenshot-2.JPG", "image/jpeg"),
                ("photo.png", "image/png"), ("Screenshot notes.txt", "text/plain"));
            var navigation = TwNavigation.Clean(pageName);

            var all = await fixture.WikiTransform(pageName, "##AttachmentGallery()");
            Assert.Empty(all.Errors);
            Assert.Equal(3, all.HtmlResult.Split("<figure").Length - 1);
            Assert.DoesNotContain("notes", all.HtmlResult);

            var masked = await fixture.WikiTransform(pageName, "##AttachmentGallery(\"Screenshot*\", :showNames=false)");
            Assert.Empty(masked.Errors);
            Assert.Equal(2, masked.HtmlResult.Split("<figure").Length - 1);
            Assert.Contains($"<a href=\"/Page/Image/{navigation}/screenshot_1_png", masked.HtmlResult);
            Assert.DoesNotContain("photo", masked.HtmlResult);
            Assert.DoesNotContain("<figcaption>", masked.HtmlResult);

            var several = await fixture.WikiTransform(pageName, "##AttachmentGallery(photo.???, *.jpg)");
            Assert.Equal(2, several.HtmlResult.Split("<figure").Length - 1);

            var none = await fixture.WikiTransform(pageName, "##AttachmentGallery(Missing*)");
            Assert.Empty(none.Errors);
            Assert.Contains("No images found.", none.HtmlResult);
        }

        [Fact]
        public async Task AttachmentCarouselShowsOnlyImagesThatMatchTheMasks()
        {
            var pageName = await CreatePageWithAttachments(("Screenshot 1.png", "image/png"), ("screenshot-2.JPG", "image/jpeg"),
                ("photo.png", "image/png"), ("Screenshot notes.txt", "text/plain"));
            var navigation = TwNavigation.Clean(pageName);

            var all = await fixture.WikiTransform(pageName, "##AttachmentCarousel()");
            Assert.Empty(all.Errors);
            Assert.Equal(3, all.HtmlResult.Split("class=\"carousel-item").Length - 1);
            Assert.DoesNotContain("notes", all.HtmlResult);

            var masked = await fixture.WikiTransform(pageName, "##AttachmentCarousel(\"Screenshot*\", :showNames=false)");
            Assert.Empty(masked.Errors);
            Assert.Equal(2, masked.HtmlResult.Split("class=\"carousel-item").Length - 1);
            Assert.Contains($"<a href=\"/Page/Image/{navigation}/screenshot_1_png", masked.HtmlResult);
            Assert.DoesNotContain("photo", masked.HtmlResult);
            Assert.DoesNotContain("tw-carousel-name", masked.HtmlResult);
            Assert.Equal(2, masked.HtmlResult.Split("data-bs-slide-to=").Length - 1);

            var several = await fixture.WikiTransform(pageName, "##AttachmentCarousel(photo.???, *.jpg)");
            Assert.Equal(2, several.HtmlResult.Split("class=\"carousel-item").Length - 1);

            var none = await fixture.WikiTransform(pageName, "##AttachmentCarousel(Missing*)");
            Assert.Empty(none.Errors);
            Assert.Contains("No images found.", none.HtmlResult);
        }

        [Fact]
        public async Task CaptionsAreShownInsteadOfFileNames()
        {
            var pageName = await CreatePageWithAttachments(("one.png", "image/png"), ("two.png", "image/png"));
            var navigation = TwNavigation.Clean(pageName);
            var repository = fixture.Artifacts.DatabaseManager.PageRepository;

            Assert.True(await repository.SetPageAttachmentCaption(navigation, "one_png", "  The <first> one  "));
            Assert.False(await repository.SetPageAttachmentCaption(navigation, "missing_png", "Nothing"));

            foreach (var function in new[] { "AttachmentGallery", "AttachmentCarousel" })
            {
                var html = (await fixture.WikiTransform(pageName, $"##{function}()")).HtmlResult;
                Assert.Contains("The &lt;first&gt; one", html);
                Assert.Contains("two.png", html);
                Assert.DoesNotContain(">one.png<", html);
            }

            //An empty caption removes it.
            Assert.True(await repository.SetPageAttachmentCaption(navigation, "one_png", " "));
            Assert.Contains(">one.png<", (await fixture.WikiTransform(pageName, "##AttachmentGallery()")).HtmlResult);
        }

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=ab__cd--EfG", "https://www.youtube-nocookie.com/embed/ab__cd--EfG")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ?t=90s", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ?start=90")]
        [InlineData("youtube.com/shorts/dQw4w9WgXcQ", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
        [InlineData("https://vimeo.com/76979871", "https://player.vimeo.com/video/76979871")]
        [InlineData("https://vimeo.com/76979871/8272103f6e", "https://player.vimeo.com/video/76979871?h=8272103f6e")]
        public async Task YouTubeAndVimeoLinksAreEmbedded(string link, string player)
        {
            var result = await fixture.WikiTransform("Media Embed Test", $"##Video({link})");

            Assert.Empty(result.Errors);
            Assert.Contains($"<iframe src=\"{player}\"", result.HtmlResult);
        }

        [Fact]
        public async Task EmbeddedVideoOptionsBecomePlayerParameters()
        {
            var html = (await fixture.WikiTransform("Media Embed Test",
                "##Video(https://youtu.be/dQw4w9WgXcQ, :width=640, :loop=true, :autoplay=true)")).HtmlResult;

            Assert.Contains("style=\"max-width: 640px\"", html);
            Assert.Contains("embed/dQw4w9WgXcQ?autoplay=1&amp;mute=1&amp;loop=1&amp;playlist=dQw4w9WgXcQ\"", html);
        }

        [Theory]
        [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://youtube.com.example.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/watch?v=bad\"id")]
        public async Task OtherLinksAreNotEmbedded(string link)
        {
            var result = await fixture.WikiTransform("Media Embed Test", $"##Video({link})");

            Assert.DoesNotContain("<iframe", result.HtmlResult);
        }

        [Theory]
        [InlineData("Gallery", "class=\"tw-gallery-item\"")]
        [InlineData("Carousel", "class=\"carousel-item")]
        public async Task ScopeFunctionsShowTheNamedImagesInOrder(string function, string itemMarker)
        {
            var other = await CreatePageWithAttachments(("far.png", "image/png"));
            var pageName = await CreatePageWithAttachments(("b__two__.png", "image/png"), ("a one.png", "image/png"), ("unused.png", "image/png"));
            var navigation = TwNavigation.Clean(pageName);
            await fixture.Artifacts.DatabaseManager.PageRepository.SetPageAttachmentCaption(TwNavigation.Clean(other), "far_png", "Far away");

            var result = await fixture.WikiTransform(pageName, $"{{{{{function}\r\n#{{b__two__.png}}#\r\n\r\n  \"a one.png\"\r\n{other}/far.png\r\n}}}}");

            Assert.Empty(result.Errors);
            var html = result.HtmlResult;
            Assert.Equal(3, html.Split(itemMarker).Length - 1);
            Assert.DoesNotContain("unused", html);
            Assert.Contains("b__two__.png", html);
            Assert.Contains("Far away", html);
            Assert.True(html.IndexOf($"/Page/Image/{navigation}/b__two___png") < html.IndexOf($"/Page/Image/{navigation}/a_one_png"));
            Assert.True(html.IndexOf($"/Page/Image/{navigation}/a_one_png") < html.IndexOf($"/Page/Image/{TwNavigation.Clean(other)}/far_png"));
        }

        [Theory]
        [InlineData("##AttachmentCarousel()", false)]
        [InlineData("##AttachmentCarousel(:auto=true)", true)]
        [InlineData("{{Carousel\r\na.png\r\nb.png\r\n}}", false)]
        [InlineData("{{Carousel(:auto=true)\r\na.png\r\nb.png\r\n}}", true)]
        [InlineData("{{Carousel(:auto=true)\r\na.png\r\n}}", false)] //There is nothing to cycle through.
        public async Task CarouselsCycleOnlyWhenAskedTo(string markup, bool cycles)
        {
            var pageName = await CreatePageWithAttachments(("a.png", "image/png"), ("b.png", "image/png"));

            var result = await fixture.WikiTransform(pageName, markup);

            Assert.Empty(result.Errors);
            Assert.Equal(cycles, result.HtmlResult.Contains("data-bs-ride=\"carousel\""));
        }

        [Fact]
        public async Task ScopeFunctionsReportImagesThatDoNotExist()
        {
            var pageName = await CreatePageWithAttachments(("real.png", "image/png"), ("notes.txt", "text/plain"));

            var result = await fixture.WikiTransform(pageName, "{{Gallery\r\nreal.png\r\nmissing.png\r\nnotes.txt\r\n}}");

            Assert.Contains(result.Errors, o => o.Contains("missing.png, notes.txt"));
        }

        [Theory]
        [InlineData("Gallery")]
        [InlineData("Carousel")]
        public async Task ScopeFunctionsInCodeBlocksAreShownNotRun(string function)
        {
            var result = await fixture.WikiTransform("Media Code Test", $"{{{{Code(wiki)\r\n{{{{{function}\r\nimage1.png\r\n}}}}\r\n}}}}");

            Assert.Empty(result.Errors);
            Assert.Contains($"{{{{{function}", result.HtmlResult);
            Assert.Contains("image1.png", result.HtmlResult);
        }

        [Fact]
        public async Task CompareLaysTheSecondImageUnderTheFirst()
        {
            var pageName = await CreatePageWithAttachments(("old.png", "image/png"), ("new.png", "image/png"));

            var result = await fixture.WikiTransform(pageName, "{{Compare\r\nold.png\r\nnew.png\r\n}}");

            Assert.Empty(result.Errors);
            Assert.Matches("tw-compare-after\" src=\"[^\"]*/new_png\"", result.HtmlResult);
            Assert.Matches("tw-compare-before\" src=\"[^\"]*/old_png\"", result.HtmlResult);
        }

        [Fact]
        public async Task ScopeFunctionsAcceptOptions()
        {
            var pageName = await CreatePageWithAttachments(("real.png", "image/png"));

            var result = await fixture.WikiTransform(pageName, "{{Gallery(:size=300, :showNames=false)\r\nreal.png\r\n}}");

            Assert.Empty(result.Errors);
            Assert.Contains("--tw-gallery-size: 300px", result.HtmlResult);
            Assert.DoesNotContain("<figcaption>", result.HtmlResult);
        }

        [Fact]
        public async Task RenamingAnAttachmentKeepsItsContentAndRefusesNamesInUse()
        {
            var pageName = await CreatePageWithAttachments(("before.png", "image/png"), ("taken.png", "image/png"));
            var navigation = TwNavigation.Clean(pageName);
            var repository = fixture.Artifacts.DatabaseManager.PageRepository;

            Assert.Equal(TwRenameAttachmentResult.NameInUse, await repository.RenamePageAttachment(navigation, "before_png", "Taken.png"));
            Assert.Equal(TwRenameAttachmentResult.NotFound, await repository.RenamePageAttachment(navigation, "missing_png", "new.png"));
            Assert.Equal(TwRenameAttachmentResult.Renamed, await repository.RenamePageAttachment(navigation, "before_png", "After Rename.png"));

            Assert.Null(await repository.GetPageFileAttachmentInfoByPageNavigationPageRevisionAndFileNavigation(navigation, "before_png"));
            var renamed = await repository.GetPageFileAttachmentByPageNavigationFileRevisionAndFileNavigation(navigation, "after_rename_png");
            Assert.NotNull(renamed);
            Assert.Equal("After Rename.png", renamed.Name);
            Assert.Equal([1, 2, 3], renamed.Data);

            //Only the case of the name changes, which is not a conflict with itself.
            Assert.Equal(TwRenameAttachmentResult.Renamed, await repository.RenamePageAttachment(navigation, "after_rename_png", "after rename.png"));
        }

        [Fact]
        public async Task VideoIsAPlayerThatStreamsTheAttachment()
        {
            var pageName = await CreatePageWithAttachments(("clip.mp4", "video/mp4"), ("still.png", "image/png"));
            var navigation = TwNavigation.Clean(pageName);

            var html = (await fixture.WikiTransform(pageName, "##Video(clip.mp4, 640, still.png)")).HtmlResult;

            Assert.Contains("<video controls preload=\"metadata\" playsinline class=\"img-fluid\" width=\"640\"", html);
            Assert.Contains($"poster=\"/Page/Binary/{navigation}/still_png\"", html);
            Assert.Contains($"<source src=\"/Page/Binary/{navigation}/clip_mp4\" type=\"video/mp4\" />", html);
            Assert.Contains("</video>", html);
        }

        [Fact]
        public async Task QuickTimeVideoIsPlayedAsMp4WithADownloadLink()
        {
            //Phones and cameras record H.264 in .mov files, which browsers play when told they are MP4.
            var pageName = await CreatePageWithAttachments(("Marlin 1895 45-70 11.MOV", "video/quicktime"));
            var navigation = TwNavigation.Clean(pageName);

            var html = (await fixture.WikiTransform(pageName, "##Video(\"Marlin 1895 45-70 11.MOV\")")).HtmlResult;

            Assert.Contains($"<source src=\"/Page/Binary/{navigation}/marlin_1895_45-70_11_mov\" type=\"video/mp4\" />", html);
            Assert.Contains("If the video does not play:", html);
            Assert.DoesNotContain("can not be played", html);
        }

        [Fact]
        public async Task FileLinkTextIsOptional()
        {
            var pageName = await CreatePageWithAttachments(("notes.txt", "text/plain"));
            var navigation = TwNavigation.Clean(pageName);

            var html = (await fixture.WikiTransform(pageName, "##File(\"notes.txt\")")).HtmlResult;

            Assert.Contains($"<a href=\"/Page/Binary/{navigation}/notes_txt\">notes.txt</a>", html);
        }

        [Fact]
        public async Task AutoplayIsAlwaysMuted()
        {
            //Browsers refuse to start a video with sound by itself.
            var pageName = await CreatePageWithAttachments(("loop.webm", "video/webm"));

            var html = (await fixture.WikiTransform(pageName, "##Video(loop.webm, :loop=true, :autoplay=true)")).HtmlResult;

            Assert.Contains(" loop autoplay muted", html);
        }

        [Fact]
        public async Task FormatsBrowsersCanNotPlayAreOfferedAsADownload()
        {
            var pageName = await CreatePageWithAttachments(("old.avi", "video/x-msvideo"));
            var navigation = TwNavigation.Clean(pageName);

            var html = (await fixture.WikiTransform(pageName, "##Video(old.avi)")).HtmlResult;

            Assert.DoesNotContain("<video", html);
            Assert.Contains("This file can not be played in the browser.", html);
            Assert.Contains($"<a href=\"/Page/Binary/{navigation}/old_avi\">Download old.avi</a>", html);
        }

        [Fact]
        public async Task AudioIsAPlayer()
        {
            var pageName = await CreatePageWithAttachments(("song.mp3", "audio/mpeg"));
            var navigation = TwNavigation.Clean(pageName);

            var html = (await fixture.WikiTransform(pageName, "##Audio(song.mp3, :loop=true)")).HtmlResult;

            Assert.Contains($"<audio controls preload=\"metadata\" loop><source src=\"/Page/Binary/{navigation}/song_mp3\" type=\"audio/mpeg\" />", html);
        }

        [Fact]
        public async Task PagesInANamespaceCanReferToEachOtherByShortName()
        {
            var ns = $"Ns{Guid.NewGuid():N}";
            await CreateNamedPageWithAttachments($"{ns} :: Gallery", ("logo.png", "image/png"), ("guide.pdf", "application/pdf"));
            var galleryNavigation = TwNamespaceNavigation.CleanAndValidate($"{ns} :: Gallery");

            var html = (await fixture.WikiTransform($"{ns} :: Article", "##Image(Gallery/logo.png)\n##File(Gallery/guide.pdf, The guide)")).HtmlResult;

            Assert.Contains($"src=\"/Page/Image/{galleryNavigation}/logo_png\"", html);
            Assert.Contains($"<a href=\"/Page/Binary/{galleryNavigation}/guide_pdf\">The guide</a>", html);
        }

        [Fact]
        public async Task AFullyNamedPageIsNotRedirectedToTheNamespace()
        {
            //"Other :: Gallery/logo.png" names its namespace, so a missing file is reported rather than looked for elsewhere.
            var ns = $"Ns{Guid.NewGuid():N}";
            await CreateNamedPageWithAttachments($"{ns} :: Gallery", ("logo.png", "image/png"));

            var html = (await fixture.WikiTransform($"{ns} :: Article", "##File(Other :: Gallery/logo.png, x)")).HtmlResult;

            Assert.Contains("File not found [Other :: Gallery/logo.png]", html);
        }

        [Fact]
        public async Task ImageAttributesCanNotAddMarkup()
        {
            var pageName = await CreatePageWithAttachments(("logo.png", "image/png"));

            var html = (await fixture.WikiTransform(pageName, "##Image(logo.png, 50, \"a\\\" onerror=\\\"alert(1)\", \"x\\\" onclick=\\\"y\")")).HtmlResult;

            Assert.DoesNotContain("\" onerror=\"", html);
            Assert.DoesNotContain("\" onclick=\"", html);
            Assert.Contains("?Scale=50\"", html);
        }

        [Fact]
        public async Task FileLinkTextCanNotAddMarkup()
        {
            var pageName = await CreatePageWithAttachments(("notes.txt", "text/plain"));

            var html = (await fixture.WikiTransform(pageName, "##File(notes.txt, \"Tom & Jerry\")")).HtmlResult;

            Assert.Contains(">Tom &amp; Jerry</a>", html);
        }

        [Fact]
        public async Task ErrorsAreShownAsText()
        {
            var pageName = await CreatePageWithAttachments();

            var html = (await fixture.WikiTransform(pageName, "##File(\"<script>alert(1)</script>.txt\", x)")).HtmlResult;

            Assert.DoesNotContain("<script>alert(1)</script>", html);
            Assert.Contains("File not found", html);
            Assert.DoesNotContain("</font></a>", html);
        }

        [Fact]
        public async Task FileNamesCanNotAddMarkup()
        {
            //An attachment's name is shown in its download link.
            var pageName = await CreatePageWithAttachments(("Tom & Jerry.avi", "video/x-msvideo"));
            var html = (await fixture.WikiTransform(pageName, "##Video(Tom & Jerry.avi)")).HtmlResult;
            Assert.Contains("Download Tom &amp; Jerry.avi</a>", html);

            //A name that is not found is shown in the error.
            html = (await fixture.WikiTransform(pageName, "##Video(\"<script>x</script>.mp4\")")).HtmlResult;
            Assert.DoesNotContain("<script>x</script>", html);
        }
    }
}
