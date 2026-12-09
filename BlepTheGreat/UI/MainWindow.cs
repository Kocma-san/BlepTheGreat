using Blep.Core;
using Brutal.GlfwApi;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.ImGuiApi.FreeType;
using Brutal.NativeFileDialogApi;
using Brutal.Numerics;
using Brutal.OpenGlApi;
using Brutal.StbApi;
using Ico.Reader;
using Serilog;
using StbImageSharp;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
namespace Blep.App.UI;

internal class Meow
{
    public readonly string LatestGameVersion = "1.22.7";
    private LauncherData Settings;
    private VersionCheckManager versionCheckManager;
    private GlfwWindow Window;

    public void Start()
    {
        Log.Logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Console().CreateLogger();
        try
        {            
            Settings = LauncherStorage.Load();
            DebugConsole.SetOpen(Settings.AppSettings.LauncherDebugMode);
            CreateWindow();
            InitializeOpenGl();
            InitializeKeybinds();
            InitializeImGui();
            NativeFileDialog.Initialize();            
            versionCheckManager = new();

            using var glfwBackend = new GlfwBackend(Window, GlfwBackend.ClientApi.OpenGL);
            using var openGlBackend = new OpenGlBackend();

            Run(glfwBackend, openGlBackend);
        }
        catch (Exception ex)
        {
            DebugConsole.SetOpen(true);
            Log.Fatal(ex, "Unhandled critical error:");
            Console.WriteLine("\n\nPress enter to continue....");
            Console.ReadLine();
        }
        finally
        {
            NativeFileDialog.Shutdown();
            ImGui.DestroyContext();
            Glfw.Terminate();
            Log.CloseAndFlush();
        }
    }

    private void ChangeWindowSize()
    {
        if (Settings.AppSettings.BiggerFont)
        {
            Glfw.PInvoke.SetWindowSize(Window, 445, 415);
        } else
        {
            Glfw.PInvoke.SetWindowSize(Window, 420, 400);
        }        
    }

    private void CreateWindow()
    {
        if (!Glfw.Init())
            throw new Exception("Failed to initialize GLFW");

        Glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 4);
        Glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 1);
        Glfw.WindowHint(GlfwWindowHint.OpenGlProfile, Glfw.Constants.GLFW_OPENGL_CORE_PROFILE);
        Glfw.WindowHint(GlfwWindowHint.Resizable, Glfw.Constants.GLFW_FALSE);

        Window = Glfw.CreateWindow(new GlfwWindow.CreateInfo
        {
            Title = "BlepTheGreat",
            Size = new int2(420, 400),
            
        });

        if (Window is null)
        {
            throw new Exception("Error during window creation!");
        }

        ChangeWindowSize();
        SetWindowIcon(Window);

        Window.MakeContextCurrent();
        Glfw.SwapInterval(1);
    }

    private unsafe void SetWindowIcon(GlfwWindow window)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Blep.App.favicon-3.png") ?? throw new Exception("Icon resource not found!");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        byte[] pngData = memory.ToArray();

        using var icon = Stb.LoadFromMemory(pngData, desiredChannels: 4);
        var glfwImage = new GlfwImage { Width = icon.Width, Height =  icon.Height, Pixels = icon.Data};
        window.SetIcon(1, glfwImage);
    }

    private void InitializeKeybinds()
    {
        Window.OnKey += (handle, key, _, _, _) =>
        {
            if (key == GlfwKey.Escape)
                handle.ShouldClose = true;
        };
    }

    private unsafe void InitializeOpenGl()
    {
        if (!Glad.Initialize(Glfw.PInvoke.GetProcAddress))
            throw new InvalidOperationException("Failed to load OpenGL functions with GLAD");

        OpenGl.ClearColor(float4.Rgb(0.2f, 0.2f, 0.2f));
    }


    private void InitializeImGui()
    {
        ImGui.CreateContext();

        ImGui.GetIO().IniFilename = null;

        var fontPath = Path.Combine(
           Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
           "arial.ttf");
        var fonts = ImGui.GetIO().Fonts;
        fonts.SetFontLoader(ImGuiFreeType.GetFontLoader());

        fonts.AddFontFromFileTTF(fontPath, 14f);

        var style = ImGui.GetStyle();
        style.WindowBorderSize = 0;
        style.WindowRounding = 0;
    }

    private void Run(GlfwBackend glfwBackend, OpenGlBackend openGlBackend)
    {
        while (!Window.ShouldClose)
        {
            Glfw.PollEvents();
            glfwBackend.NewFrame();
            openGlBackend.NewFrame();

            versionCheckManager.Update();

            ImGui.NewFrame();
            ImString.SharedStorage.Reset();
            var fontSize = Settings.AppSettings.BiggerFont ? 16f : 14f;
            ImGui.PushFont(null, fontSize);
            DrawUi();
            ImGui.PopFont();
            ImGui.Render();

            OpenGl.Clear(GlClearBit.Color);
            openGlBackend.RenderDrawData(ImGui.GetDrawData());
            Window.SwapBuffers();
        }
    }

    private void DrawUi()
    {
        var windowSize = Window.FramebufferSize;
        ImGui.SetNextWindowSize(new float2(windowSize.X, windowSize.Y), ImGuiCond.Always);
        ImGui.SetNextWindowPos(new float2(0f, 0f));

        var windowFlags = ImGuiWindowFlags.NoResize
            | ImGuiWindowFlags.NoScrollbar
            | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.MenuBar
            | ImGuiWindowFlags.NoTitleBar
            | ImGuiWindowFlags.NoMove;

        if (ImGui.Begin("BlepTheGreat"u8, windowFlags))
        {
            if (ImGui.BeginMenuBar())
            {
                if (ImGui.BeginMenu("File"u8))
                {
                    //if (ImGui.MenuItem("Save Settings"u8))
                    //{
                    //    SaveCurrentSettings();
                    //}
                    if (ImGui.MenuItem("Throw an error"u8))
                    {
                        throw new Exception("test error");
                    }
                    if (ImGui.MenuItem("Load Settings"u8))
                    {
                        Settings = LauncherStorage.Load();
                    }
                    if (ImGui.MenuItem("Restore Settings"u8))
                    {
                        Settings = LauncherStorage.CreateDefault(true);
                    }
                    if (ImGui.MenuItem("Exit"u8))
                    {
                        Window.ShouldClose = true;
                    }
                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("Settings"u8))
                {
                    bool closeLauncher = Settings.AppSettings.CloseLauncherAfterGameStart;
                    if (ImGui.MenuItem("Close launcher after game start"u8, selected: closeLauncher))
                    {
                        Settings.AppSettings.CloseLauncherAfterGameStart = !closeLauncher;
                        SaveCurrentSettings();
                    }
                    bool launcherDebugMode = Settings.AppSettings.LauncherDebugMode;
                    if (ImGui.MenuItem("Launcher debug mode"u8, selected: launcherDebugMode))
                    {
                        Settings.AppSettings.LauncherDebugMode = !launcherDebugMode;
                        SaveCurrentSettings();
                        DebugConsole.SetOpen(!launcherDebugMode);
                    }
                    bool biggerFont = Settings.AppSettings.BiggerFont;
                    if (ImGui.MenuItem("Bigger font"u8, selected: biggerFont))
                    {
                        Settings.AppSettings.BiggerFont = !biggerFont;
                        SaveCurrentSettings();
                        ChangeWindowSize();
                    }
                    ImGui.EndMenu();
                }
                ImGui.EndMenuBar();
            }

            ImGui.Text($"Latest game version: {LatestGameVersion}");
            ImGui.SameLine();
            var downloadLink = string.Format("https://cdn.vintagestory.at/gamefiles/stable/vs_install_win-x64_{0}.exe", LatestGameVersion);
            if (ImGui.Button("Download Latest"u8))
            {
                Process.Start("explorer", downloadLink);
            }
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip($"Открывает браузер и загружает игру с официальной страницы\n{downloadLink}");
            }

            // -- Profiles Section --

            ImGui.Separator();

            var selectedProfile = Settings.SelectedProfile;
            var profileName = selectedProfile?.Name ?? "Not Selected";
            ImGui.SetNextItemWidth(250f);
            if (ImGui.BeginCombo("##1"u8, profileName))
            {
                foreach (Profile profile in Settings.Profiles)
                {
                    bool isSelected = profile == selectedProfile;
                    if (ImGui.Selectable(profile.Name, isSelected))
                    {
                        selectedProfile = profile;
                        Settings.SelectedProfileId = profile.Id;
                        SaveCurrentSettings();
                    }
                    if (isSelected)
                        ImGui.SetItemDefaultFocus();
                }
                ImGui.EndCombo();
            }
            ImGui.SameLine();
            if (ImGui.Button("Create Profile"u8))
            {
                var profile = new Profile { Name = $"Profile {Settings.Profiles.Count + 1}" };
                Settings.Profiles.Add(profile);
                Settings.SelectedProfileId = profile.Id;
                SaveCurrentSettings();
            }
            if (selectedProfile is not null)
            {
                ImGui.SameLine();
                if (ImGui.Button("Delete"u8))
                {
                    Settings.Profiles.Remove(selectedProfile);
                    SaveCurrentSettings();
                }
                ImGui.Text($"Game directory: {selectedProfile.GameDirectory ?? "Not specified"}");
                if (ImGui.Button("Change directory"u8))
                {
                    string defaultPath = Directory.Exists(selectedProfile.GameDirectory)
                        ? selectedProfile.GameDirectory
                        : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    string path = NativeFileDialog.OpenDialog(new FolderDialogInfo { DefaultPath = defaultPath }, out var result);

                    if (result == NativeFileDialog.Result.Okay)
                    {
                        selectedProfile.GameDirectory = path;
                        SaveCurrentSettings();
                    }
                }
                //bool gameDebugMode = selectedProfile.GameDebugMode;
                //if (ImGui.Checkbox("Game debug console"u8, ref gameDebugMode))
                //{
                //    selectedProfile.GameDebugMode = gameDebugMode;
                //    SaveCurrentSettings();
                //}

                ImGui.Separator();
                ImInputString nameInputBuffer = new(24, selectedProfile.PlayerName);
                if (ImGui.InputText("Name"u8, nameInputBuffer))
                {
                    selectedProfile.PlayerName = nameInputBuffer.ToString();
                }
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetItemTooltip("Your in-game name"u8);
                }
                ImInputString uidInputBuffer = new(24, selectedProfile.PlayerUID);
                if (ImGui.InputText("UID"u8, uidInputBuffer))
                {
                    selectedProfile.PlayerUID = uidInputBuffer.ToString();
                }
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Your unique identifier. You don't need to change it, but if\nyou really want to..."u8);
                }
                ImGui.SameLine();
                if (ImGui.Button("Randomize"u8))
                {
                    selectedProfile.PlayerUID = Profile.GenPlayerUid();
                }
                if (ImGui.Button("Save Name/UID"u8))
                {
                    SaveCurrentSettings();
                }

                // -- Launch Section --

                ImGui.Separator();
                if (selectedProfile.GameDirectory is not null)
                {
                    ImGui.Text($"Game version: {versionCheckManager.CurrentVersion}");
                    ImGui.SameLine();
                    if (ImGui.Button("Check version"u8))
                    {
                        versionCheckManager.CheckCurrent(selectedProfile.GameDirectory);
                    }
                    if (ImGui.Button("Launch"u8))
                    {
                        Launch();
                    }
                    ImGui.SameLine();
                    if (ImGui.Button("Patch"u8))
                    {
                        Patcher.PatchAll(selectedProfile.GameDirectory, selectedProfile.PlayerName, selectedProfile.PlayerUID);
                    }
                    ImGui.SameLine();
                    if (ImGui.Button("UnPatch"u8))
                    {
                        Patcher.UnPatch(selectedProfile.GameDirectory);
                    }
                }
                ImGui.Separator();
                ImGui.BulletText("Патч позволяет входить в игру без вводе корректных данных.\n"u8);
                ImGui.BulletText("Патчить нужно только в двух случаях: если поменяли ник/uid\n"u8 +
                                 "или при первом запуске игры."u8);
                ImGui.BulletText("При запуске просто нажмите Login, оставив поля пустыми.\n"u8 +
                                 "Если ник не сменился, выйдите из аккаунта и зайдите вновь.\n"u8);
                ImGui.BulletText("Не распространяйте свой UID, ведь он может быть важен\n"u8 +
                                 "при подключении к некоторым серверам."u8);
            }
            else
            {
                ImGui.Text("No profile selected"u8);
            }            
        }
        ImGui.End();
    }

    private void SaveCurrentSettings()
    {
        LauncherStorage.Save(Settings);
    }

    private void Launch()
    {
        var currentProfile = Settings.SelectedProfile;

        if (currentProfile is null)
        {
            Log.Information("Profile is not specified! Can not launch game");
            return;
        }
        if (string.IsNullOrEmpty(currentProfile.GameDirectory))
        {
            Log.Information("Game directory is not specified! Can not launch game");
            return;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(currentProfile.GameDirectory, "Vintagestory.exe"),
                WorkingDirectory = currentProfile.GameDirectory,
            };

            var process = Process.Start(startInfo);

            if (process is null)
                throw new Exception($"Can not start process. StartInfo: {startInfo}");

            Log.Information("Game succesfully launched. PID {pID}", process.Id);

            if (Settings.AppSettings.CloseLauncherAfterGameStart)
                Window.ShouldClose = true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during game start:");
        }
    }
}
