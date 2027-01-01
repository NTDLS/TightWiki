using Autofac;
using Autofac.Extensions.DependencyInjection;
using Dapper;
using DiffPlex;
using DiffPlex.DiffBuilder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NTDLS.Helpers;
using System.Security.Claims;
using TightWiki.Engine;
using TightWiki.Library;
using TightWiki.Library.Dummy;
using TightWiki.Plugin;
using TightWiki.Plugin.Interfaces;
using TightWiki.Plugin.Interfaces.Repository;
using TightWiki.Repository.Helpers;
using TightWiki.Translations;
using static TightWiki.Plugin.TwConstants;

namespace TightWiki
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            SqlMapper.AddTypeHandler(new GuidTypeHandler());

            var builder = WebApplication.CreateBuilder(args);

            var databaseManager = new DatabaseManager(builder.Configuration);
            bool wasDatabaseUpgraded = await databaseManager.ApplyDatabaseUpgradeScripts(databaseManager.Logger);

            var initializedMessage = Localize("Database initialization completed.");
            databaseManager.Logger.LogInformation(initializedMessage);
            Console.WriteLine(initializedMessage);

            //This is the minimum log level for the database logger, which is used for logging application events and errors to the database.
            var minimumLogLevel = Enum.Parse<LogLevel>(builder.Configuration.GetValue("EventLogLevel", LogLevel.Information.ToString()));

            builder.Logging.ClearProviders();
            builder.Logging.AddProvider(new DatabaseLoggerProvider(databaseManager.LoggingRepository, minimumLogLevel));

            var userConnectionString = databaseManager.UsersRepository.UsersFactory.Ephemeral(o => o.NativeConnection.ConnectionString);
            builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(userConnectionString));

            var wikiConfigurationManager = new WikiConfigurationManager(builder.Configuration, databaseManager);

            // Add DiffPlex services.
            builder.Services.AddScoped<IDiffer, Differ>();
            builder.Services.AddScoped<ISideBySideDiffBuilder>(sp =>
                new SideBySideDiffBuilder(sp.GetRequiredService<IDiffer>()));

            var membershipConfig = await databaseManager.ConfigurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.Membership);
            var requireConfirmedAccount = membershipConfig.Value<bool>("Require Email Verification");

            // Add services to the container.
            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            // Adds support for controllers and views
            builder.Services.AddControllersWithViews(config =>
                {
                    config.ModelBinderProviders.Insert(0, new TwInvariantDecimalModelBinderProvider());
                })
                .AddXmlSerializerFormatters()
                .AddXmlDataContractSerializerFormatters();

            //All of the UI text comes from Translations.db via NTDLS.Localization.
            NTDLS.Localization.LocalizationDiagnostics.OnWarning = (message, exception) => Console.Error.WriteLine(exception == null ? message : $"{message} {exception.Message}");
            NTDLS.Localization.LocalizationDiagnostics.OnError = (message, exception) => Console.Error.WriteLine(exception == null ? message : $"{message} {exception}");

            builder.Services.AddScoped<ITwSharedLocalizationText, SharedLocalizationText>();

            builder.Services.AddRazorPages();

            var supportedCultures = new SupportedCultures();
            builder.Services.AddSingleton(x => supportedCultures);

            builder.Services.Configure<RequestLocalizationOptions>(opts =>
            {
                opts.DefaultRequestCulture = new RequestCulture("en");
                // Formatting numbers, dates, etc.
                opts.SupportedCultures = supportedCultures.UICompleteCultures;
                // UI strings that we have localized.
                opts.SupportedUICultures = supportedCultures.UICompleteCultures;

                opts.RequestCultureProviders = new List<IRequestCultureProvider>
                {
                    //new Routing.LanguageRouteRequestCultureProvider(supportedCultures),
                    new QueryStringRequestCultureProvider(),
                    new CookieRequestCultureProvider(),
                    new AcceptLanguageHeaderRequestCultureProvider(),
                };
            });
            builder.Services.AddSingleton<RequestLocalizationOptions>();
            //builder.Services.AddSingleton<ITwManagedDataStorage>(dataStuff);
            builder.Services.AddSingleton(wikiConfigurationManager);
            builder.Services.AddSingleton(wikiConfigurationManager.WikiConfiguration);
            builder.Services.AddSingleton<ITwEmailSender, EmailSender>();
            builder.Services.AddSingleton<SignupNotificationService>();
            builder.Services.AddSingleton<ITwConfigurationRepository>(databaseManager.ConfigurationRepository);
            builder.Services.AddSingleton<ITwLoggingRepository>(databaseManager.LoggingRepository);
            builder.Services.AddSingleton<ITwEmojiRepository>(databaseManager.EmojiRepository);
            builder.Services.AddSingleton<ITwStatisticsRepository>(databaseManager.StatisticsRepository);
            builder.Services.AddSingleton<ITwPageRepository>(databaseManager.PageRepository);
            builder.Services.AddSingleton<ITwUsersRepository>(databaseManager.UsersRepository);
            builder.Services.AddSingleton(databaseManager.ApiTokenRepository);
            builder.Services.AddSingleton(databaseManager.ContributionRepository);
            builder.Services.AddSingleton<ITwDatabaseManager>(databaseManager);
            builder.Services.AddSingleton(new TightWiki.Repository.TwAttachmentUploads(databaseManager.AttachmentStorage));

            builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = requireConfirmedAccount)
                .AddEntityFrameworkStores<ApplicationDbContext>();

            //This cookie holds the external sign in while the user completes the signup form, the default is only 5 minutes.
            builder.Services.ConfigureExternalCookie(options => options.ExpireTimeSpan = TimeSpan.FromMinutes(30));

            var externalAuthenticationConfig = await databaseManager.ConfigurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.ExternalAuthentication);
            var basicConfig = await databaseManager.ConfigurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.Basic);
            var cookiesConfig = await databaseManager.ConfigurationRepository.GetConfigurationEntryValuesByGroupName(TwConfigGroup.Cookies);

            var authentication = builder.Services.AddAuthentication()
                .AddCookie("CookieAuth", options =>
                {
                    options.Cookie.Name = basicConfig.Value<string>("Name").EnsureNotNull();
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.LoginPath = $"{wikiConfigurationManager.WikiConfiguration.BasePath}/Identity/Account/Login";
                    options.ExpireTimeSpan = TimeSpan.FromHours(cookiesConfig.Value<int>("Expiration Hours"));
                    options.SlidingExpiration = true;
                    options.Cookie.IsEssential = true;

                })
                .AddScheme<AuthenticationSchemeOptions, TwApiTokenAuthenticationHandler>(TwApiTokenAuthenticationHandler.SchemeName, null);

            var persistKeysPath = cookiesConfig.Value("Persist Keys Path", string.Empty);
            if (string.IsNullOrEmpty(persistKeysPath) == false)
            {
                if (CanReadWrite(persistKeysPath))
                {
                    // Add persistent data protection
                    builder.Services.AddDataProtection()
                        .PersistKeysToFileSystem(new DirectoryInfo(persistKeysPath))
                        .SetApplicationName(basicConfig.Value<string>("Name").EnsureNotNull());
                }
                else
                {
                    await databaseManager.LoggingRepository.WriteException(Localize("Cannot read/write to the specified path for persistent keys: {0}. Check the configuration and path permission.", persistKeysPath));
                }
            }

            if (externalAuthenticationConfig.Value<bool>("Google : Use Google Authentication"))
            {
                var clientId = externalAuthenticationConfig.Value<string>("Google : ClientId");
                var clientSecret = externalAuthenticationConfig.Value<string>("Google : ClientSecret");

                if (clientId != null && clientSecret != null && !string.IsNullOrEmpty(clientId) && !string.IsNullOrEmpty(clientSecret))
                {
                    authentication.AddGoogle(options =>
                    {
                        options.ClientId = clientId;
                        options.ClientSecret = clientSecret;

                        options.Events = new OAuthEvents
                        {
                            OnRemoteFailure = context =>
                            {
                                context.Response.Redirect(TwNotifyUrl.Build(wikiConfigurationManager.WikiConfiguration.BasePath, error: Localize("External login was canceled.")));
                                context.HandleResponse();
                                return Task.CompletedTask;
                            }
                        };
                    });
                }
            }

            if (externalAuthenticationConfig.Value<bool>("Microsoft : Use Microsoft Authentication"))
            {
                var clientId = externalAuthenticationConfig.Value<string>("Microsoft : ClientId");
                var clientSecret = externalAuthenticationConfig.Value<string>("Microsoft : ClientSecret");

                if (clientId != null && clientSecret != null && !string.IsNullOrEmpty(clientId) && !string.IsNullOrEmpty(clientSecret))
                {
                    authentication.AddMicrosoftAccount(options =>
                    {
                        options.ClientId = clientId;
                        options.ClientSecret = clientSecret;

                        options.Events = new OAuthEvents
                        {
                            OnRemoteFailure = context =>
                            {
                                context.Response.Redirect(TwNotifyUrl.Build(wikiConfigurationManager.WikiConfiguration.BasePath, error: Localize("External login was canceled.")));
                                context.HandleResponse();
                                return Task.CompletedTask;
                            }
                        };

                    });
                }
            }

            if (externalAuthenticationConfig.Value<bool>("OIDC : Use OIDC Authentication"))
            {
                var authority = externalAuthenticationConfig.Value<string>("OIDC : Authority");
                var clientId = externalAuthenticationConfig.Value<string>("OIDC : ClientId");
                var clientSecret = externalAuthenticationConfig.Value<string>("OIDC : ClientSecret");

                if (!string.IsNullOrEmpty(authority) && !string.IsNullOrEmpty(clientId) && !string.IsNullOrEmpty(clientSecret))
                {
                    authentication.AddOpenIdConnect("oidc", options =>
                    {
                        options.Authority = authority;
                        options.ClientId = clientId;
                        options.ClientSecret = clientSecret;
                        options.ResponseType = "code";

                        options.SaveTokens = true;
                        options.GetClaimsFromUserInfoEndpoint = true;

                        options.Scope.Clear();
                        options.Scope.Add("openid");
                        options.Scope.Add("profile");
                        options.Scope.Add("email");

                        options.TokenValidationParameters = new TokenValidationParameters
                        {
                            NameClaimType = "name",
                            RoleClaimType = "role"
                        };

                        options.Events = new OpenIdConnectEvents
                        {
                            OnRemoteFailure = context =>
                            {
                                context.Response.Redirect(TwNotifyUrl.Build(wikiConfigurationManager.WikiConfiguration.BasePath, error: "OIDC login was canceled."));
                                context.HandleResponse();
                                return Task.CompletedTask;
                            }
                        };
                    });
                }
            }

            var pluginFolder = Path.Combine(Environment.CurrentDirectory, "Plugins");
            PluginLoader.LoadPlugins(databaseManager.Logger, pluginFolder);

            builder.Services.AddControllersWithViews();

            //Whether /mcp is available and who may call it is decided per request, see MapMcp below.
            //The instructions are sent to the client when it connects, which it puts in front of the model.
            builder.Services.AddMcpServer(options => options.ServerInstructions =
                    $"""
                    This server gives access to the wiki "{wikiConfigurationManager.WikiConfiguration.Name}", which runs on TightWiki.
                    TightWiki uses its own markup language, not Markdown, so read get_wiki_syntax_help before creating or editing a page.
                    After saving a page, fix any errors that are returned.
                    To change part of a page use edit_page. To keep pages in step with source files, store a hash of each file as the
                    sourceHash of its page, list_namespace_pages returns them all so that only out of date pages have to be read.
                    """)
                .WithHttpTransport(options => options.Stateless = true)
                .WithTools<TwMcpReadTools>()
                .WithTools<TwMcpWriteTools>();

            builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
            builder.Host.ConfigureContainer<ContainerBuilder>(containerBuilder =>
            {
                containerBuilder.RegisterType<WikiEngine>().As<ITwEngine>().SingleInstance();
            });

            builder.Services.ConfigureApplicationCookie(options =>
            {
                if (!string.IsNullOrEmpty(wikiConfigurationManager.WikiConfiguration.BasePath))
                {
                    options.LoginPath = new PathString($"{wikiConfigurationManager.WikiConfiguration.BasePath}/Identity/Account/Login");
                    options.LogoutPath = new PathString($"{wikiConfigurationManager.WikiConfiguration.BasePath}/Identity/Account/Logout");
                    options.AccessDeniedPath = new PathString($"{wikiConfigurationManager.WikiConfiguration.BasePath}/Identity/Account/AccessDenied");
                    options.Cookie.Path = wikiConfigurationManager.WikiConfiguration.BasePath; // Ensure the cookie is scoped to the sub-site path.
                }
                else
                {
                    options.LoginPath = new PathString("/Identity/Account/Login");
                    options.LogoutPath = new PathString("/Identity/Account/Logout");
                    options.AccessDeniedPath = new PathString("/Identity/Account/AccessDenied");
                    options.Cookie.Path = "/"; // Use root path if no base path is set.
                }
            });

            //In case this site sits behind a reverse proxy, we need to configure the ForwardedHeadersOptions to read the
            //  X-Forwarded-For and X-Forwarded-Proto headers. This is important for things like generating correct URLs and handling HTTPS correctly.
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });

            var app = builder.Build();

            // First, before anything reads Request.Scheme/Host (authentication challenges, redirects, HSTS).
            app.UseForwardedHeaders();

            TwSignedUrl.Initialize(app.Services.GetRequiredService<IDataProtectionProvider>());

            //Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseMiddleware<ExceptionHandlingMiddleware>();

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            if (!string.IsNullOrEmpty(wikiConfigurationManager.WikiConfiguration.BasePath))
            {
                app.UsePathBase(wikiConfigurationManager.WikiConfiguration.BasePath);

                // Redirect root requests to basePath (something like '/TightWiki').
                app.Use(async (context, next) =>
                {
                    if (context.Request.Path == "/")
                    {
                        context.Response.Redirect(wikiConfigurationManager.WikiConfiguration.BasePath);
                        return;
                    }
                    await next();
                });

                app.UseStaticFiles(new StaticFileOptions
                {
                    OnPrepareResponse = ctx =>
                    {
                        ctx.Context.Request.PathBase = wikiConfigurationManager.WikiConfiguration.BasePath;
                    }
                });
            }

            var localizationOptions = app.Services
                .GetRequiredService<IOptions<RequestLocalizationOptions>>()
                .Value;

            app.UseRequestLocalization(localizationOptions);

            app.UseRouting();

            app.UseAuthentication(); // Ensures the authentication middleware is configured
            app.UseAuthorization();

            app.MapRazorPages();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Page}/{action=Display}");

            app.MapControllerRoute(
                name: "Page_Edit",
                pattern: "Page/{givenCanonical}/Edit");

            //Like /v1/, the MCP endpoint is answered only when enabled and authenticated only by an API token, never by the
            //  sign-in cookie. The gate wraps the endpoint itself, so wiki pages that happen to live under /mcp are untouched.
            app.MapMcp("/mcp").Add(endpointBuilder =>
            {
                var mcpEndpoint = endpointBuilder.RequestDelegate!;
                endpointBuilder.RequestDelegate = async context =>
                {
                    var wikiConfiguration = context.RequestServices.GetRequiredService<TwConfiguration>();
                    if (!wikiConfiguration.EnableApi || !wikiConfiguration.EnableMcp)
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        await context.Response.WriteAsJsonAsync(new { error = Localize("Not found.") });
                        return;
                    }

                    try
                    {
                        var authentication = await context.AuthenticateAsync(TwApiTokenAuthenticationHandler.SchemeName);
                        if (authentication.Failure != null)
                        {
                            context.Response.Headers.WWWAuthenticate = "Bearer";
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            await context.Response.WriteAsJsonAsync(new { error = Localize("The API token is not valid.") });
                            return;
                        }

                        context.User = authentication.Principal ?? new ClaimsPrincipal(new ClaimsIdentity());
                    }
                    catch (Exception ex)
                    {
                        context.RequestServices.GetRequiredService<ILogger<Program>>().LogError(ex, "Error in the MCP endpoint while authenticating the request");
                        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                        await context.Response.WriteAsJsonAsync(new { error = Localize("The request failed.") });
                        return;
                    }

                    await mcpEndpoint(context);
                };
            });

            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;
                var logger = services.GetRequiredService<ILogger<Program>>();
                var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
                var tightEngine = services.GetRequiredService<ITwEngine>();

                if (wasDatabaseUpgraded)
                {
                    try
                    {
                        await databaseManager.ApplyAllSeedData(new TwVerbatimLocalizationText(), userManager, tightEngine,
                            [TwDefaultDataType.Configurations,
                            TwDefaultDataType.FeatureTemplates,
                            TwDefaultDataType.HelpPages]);

                        await wikiConfigurationManager.ReloadAll();
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, Localize("An error occurred while applying seed data after database upgrade."));
                    }
                }

                try
                {
                    databaseManager.UsersRepository.ValidateEncryptionAndCreateAdminUser(userManager);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, Localize("An error occurred while validating encryption or creating the admin user."));
                }
            }

            /*
            using (var scope = app.Services.CreateScope())
            {
                var tightEngine = scope.ServiceProvider.GetRequiredService<ITwEngine>();
                var selfDocument = new SelfDocument(tightEngine);
                await selfDocument.CreateNotExisting();
            }
            */

            app.Lifetime.ApplicationStarted.Register(() =>
            {
                var readyMessage = Localize("Application initialization complete. Ready for connections!");
                databaseManager.Logger.LogInformation(readyMessage);
                Console.WriteLine(readyMessage);

                //Attachments uploaded before they were stored on disk are moved there in the background. Until each one is
                //  moved it is still read from the database, so the site does not need to wait for this.
                _ = Task.Run(() => MoveAttachmentContentToStorage(databaseManager, app.Lifetime.ApplicationStopping));
            });

            app.Run();
        }

        private static async Task MoveAttachmentContentToStorage(DatabaseManager databaseManager, CancellationToken cancellationToken)
        {
            try
            {
                var (moved, failed, remaining) = await databaseManager.PageRepository.MoveAttachmentContentToStorage(cancellationToken);

                if (moved > 0 || failed > 0 || remaining > 0)
                {
                    var message = $"Attachment migration: moved {moved:n0} attachment revisions from the database to {databaseManager.AttachmentStorage.RootPath}."
                        + (failed > 0 ? $" {failed:n0} could not be moved and are still read from the database, see the logged errors." : string.Empty)
                        + (remaining > 0 ? $" {remaining:n0} remain because the site was stopping, they will be moved at the next start." : string.Empty);

                    databaseManager.Logger.LogInformation(message);
                    Console.WriteLine(message);
                }
            }
            catch (Exception ex)
            {
                databaseManager.Logger.LogError(ex, "Attachment migration failed.");
            }
        }

        private static bool CanReadWrite(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                string tempFilePath = Path.Combine(path, Path.GetRandomFileName());
                File.WriteAllText(tempFilePath, "test");
                File.Delete(tempFilePath);
            }
            catch
            {
                return false;
            }

            return true;
        }
    }
}
