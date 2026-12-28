using System;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Simpiens.Client;
using Simpiens.Diagnostics;
using Simpiens.Hosting;

namespace Simpiens.Desktop
{
    /// <summary>The desktop game: <c>dotnet run --project dotnet/Simpiens.Desktop -- [options]</c>.</summary>
    public static class Program
    {
        private const string Usage = @"Simpiens (desktop)

  --seed N             simulation seed (default: the default seed)
  --session ID         session to play (default: the outpost)
  --view iso|top       isometric, the main view (default), or top-down; V switches in the game
  --width W --height H window size (default: the size, or full screen, picked in the game's menu, or 1920 x 1080)
  --no-vsync           don't wait for the display's refresh
  --no-audio           mute and disable procedural audio initialization
  --play               skip the title screen and launch directly into the outpost
  --ticks-per-frame N  run N ticks every frame instead of following real time (fast-forward)
  --playtest           the playtest tools in a crawler's dossier, Max Trust and Down (always on in Debug builds)
  --help               this text

Logging: warnings and errors go to standard error. SIMPIENS_LOG, SIMPIENS_LOG_FILE and SIMPIENS_LOG_FOCUS choose
more (AGENTS.md, Logging).";

        [STAThread]
        public static int Main(string[] args)
        {
            var options = new ClientOptions { Audio = true };
            bool sized = false;
            bool bypassTitle = false;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--seed": options.Seed = ulong.Parse(Next(args, ref i), CultureInfo.InvariantCulture); bypassTitle = true; break;
                    case "--session": options.SessionId = Next(args, ref i); bypassTitle = true; break;
                    case "--view": options.View = ParseView(Next(args, ref i)); break;
                    case "--width": options.Width = int.Parse(Next(args, ref i), CultureInfo.InvariantCulture); sized = true; break;
                    case "--height": options.Height = int.Parse(Next(args, ref i), CultureInfo.InvariantCulture); sized = true; break;
                    case "--no-vsync": options.VSync = false; break;
                    case "--no-audio": options.Audio = false; break;
                    case "--play": bypassTitle = true; break;
                    case "--ticks-per-frame": options.TicksPerUpdate = int.Parse(Next(args, ref i), CultureInfo.InvariantCulture); bypassTitle = true; break;
                    case "--playtest": options.PlaytestTools = true; break; // in any build: the producer playtests in Release (2026-11-21)
                    case "--help":
                        Console.WriteLine(Usage);
                        return 0;
                    default:
                        Console.Error.WriteLine($"Unknown option '{args[i]}'.\n\n{Usage}");
                        return 64;
                }
            }

            options.StartAtTitle = !bypassTitle;
            options.UiMotion = true; // windows arrive and figures roll (the UI polish plan, U7)
            options.SnapZoom = true; // crisp whole art-pixel zoom tiers (Epic ATMOSPHERE, ATM-3)
            options.StoryScenes = true; // the story's hard cutscenes: the breach (Epic 10 Part 3, K10.5d)
            options.SkillScenes = true; // the skills' moments: a technique picked by one of the patron's people (Epic 11, S4.8)
            options.MorningCard = true; // dawn digest card (Epic LIFE-2, L6.6, Q10)
            options.ObjectivesGuide = true; // Day-1 welcome & objectives guide (Epic SHELL, D8)
#if DEBUG
            // Development builds offer the Dev Map (the canary pens) through the session switch, as Unity's editor did,
            // the demonstration cutscenes (F10, and dynamic scenes over play) and the frame's timings (F3)
            options.DemoScenes = true;
            options.TimingsOverlay = true;
            options.ShowDebugIds = true;
            options.PlaytestTools = true; // Max trust and Down in the dossier
            options.ConfigureServices = services => Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Simpiens.Core.Session.ISessionDefinition>(services, new Simpiens.Testing.Sessions.CanaryPenSession());
#endif
            ConsoleSimLogSink.Install();
            var logging = SimLogSettings.FromEnvironment();
            if (Environment.GetEnvironmentVariable("SIMPIENS_LOG") == null) logging.ConsoleMinimumLevel = LogLevel.Warning;
            SimLog.Configure(logging);
            // The window's size and full screen picked in the menu are kept for the next game; a size on the command line wins
            options.SettingsFile = ClientSettings.DefaultPath();
            var settings = ClientSettings.Load(options.SettingsFile);
            if (!sized && settings.HasWindowSize)
            {
                options.Width = settings.WindowWidth;
                options.Height = settings.WindowHeight;
            }
            options.FullScreen = !sized && settings.FullScreen;
            options.AudioSettings = settings.ToAudioSettings();
            options.Autosave = settings.Autosave;
            options.SnapZoom = settings.SnapZoom;
            options.UiMotion = settings.UiMotion;
            options.ObjectivesGuide = settings.ObjectivesGuide;
            options.MorningCard = settings.MorningCard;
            options.UiScalePercent = settings.UiScalePercent;
            options.CameraPanSpeedPercent = settings.CameraPanSpeedPercent;
            options.EdgeScroll = settings.EdgeScroll;
            options.PauseOnCrisis = settings.PauseOnCrisis;
            if (settings.KeyBindingOverrides.Count > 0)
                options.KeyBindingOverrides = new System.Collections.Generic.Dictionary<Simpiens.Presentation.InputAction, Microsoft.Xna.Framework.Input.Keys[]>(settings.KeyBindingOverrides);
            try
            {
                using var game = new SimpiensGame(options);
                game.Run();
            }
            finally
            {
                SimLog.Shutdown();
            }
            return 0;
        }

        private static Simpiens.Presentation.ViewMode ParseView(string value)
        {
            switch (value)
            {
                case "iso": case "isometric": return Simpiens.Presentation.ViewMode.Isometric;
                case "top": case "top-down": return Simpiens.Presentation.ViewMode.TopDown;
                default: throw new System.ArgumentException($"--view takes iso or top, not '{value}'.");
            }
        }

        private static string Next(string[] args, ref int i)
        {
            if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} needs a value.");
            return args[++i];
        }
    }
}
