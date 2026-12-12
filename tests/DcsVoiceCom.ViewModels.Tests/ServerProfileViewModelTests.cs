using DcsVoiceCom.Config;
using DcsVoiceCom.DcsHook;
using DcsVoiceCom.Profiles;

namespace DcsVoiceCom.ViewModels.Tests;

public class ServerProfileViewModelTests
{
    private static readonly DcsSession Reapers = new()
    {
        Multiplayer = true, Server = "ShadowReapers Dynamic Campaign Modern PvE", Address = "65.109.30.115:10321",
        Mission = "SRDCModernCaucasus", Map = "Caucasus",
    };

    private static MainViewModel Create(Workspace ws, FakeDialogs dialogs, FakeRuntime? runtime = null)
    {
        var vm = new MainViewModel(ws.Store, ws.Definitions, dialogs, InlineUiThread.Instance);
        if (runtime != null) vm.AttachRuntime(runtime);
        return vm;
    }

    [Fact]
    public void Lists_server_profiles_after_aircraft_and_offers_them_to_pin()
    {
        using var ws = new Workspace();
        ws.SaveTestJet();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var vm = Create(ws, new FakeDialogs());

        Assert.Equal(["TestJet", "server-Reapers", "common"], vm.Profiles.Select(p => p.Name));
        Assert.Equal("Reapers (server)", vm.Profiles[1].Display);
        Assert.Equal(["Auto", "TestJet"], vm.OverrideOptions);
        Assert.Equal(["Auto", "Reapers"], vm.ServerOverrideOptions);

        vm.SelectedProfile = vm.Profiles[1];
        Assert.True(vm.IsServerProfile);
        Assert.False(vm.CanSeed);
        Assert.Equal("ShadowReapers*", vm.ServersText);
        vm.SelectedProfile = vm.Profiles[0];
        Assert.False(vm.IsServerProfile);
    }

    [Fact]
    public void Aircraft_profiles_come_first_even_when_they_sort_after_common_and_server()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "ZZ-Jet" });
        ws.Store.Save(new Profile { Aircraft = "A-10C" });
        ws.Store.Save(new Profile { Aircraft = "server-Alpha", Servers = ["Alpha"] });
        ws.Store.Save(new Profile { Aircraft = ProfileStore.CommonProfileName });
        var vm = Create(ws, new FakeDialogs());

        Assert.Equal(["A-10C", "ZZ-Jet", "server-Alpha", "common"], vm.Profiles.Select(p => p.Name));
        Assert.Equal([true, true, false, false], vm.Profiles.Select(p => p.IsAircraft));
    }

    [Fact]
    public void New_server_profile_starts_from_the_current_server_and_saves_edited_servers()
    {
        using var ws = new Workspace();
        var dialogs = new FakeDialogs();
        dialogs.PromptAnswers.Enqueue("ShadowReapers*");
        var runtime = new FakeRuntime { DcsAircraft = "TestJet", Session = Reapers };
        var vm = Create(ws, dialogs, runtime);

        vm.NewServerProfileCommand.Execute(null);

        Assert.Equal(Reapers.Server, dialogs.LastInitial);
        Assert.Equal("server-ShadowReapers", vm.SelectedProfile!.Name);
        Assert.Equal(["ShadowReapers*"], ws.Store.TryLoad("server-ShadowReapers")!.Servers);
        Assert.True(runtime.Reloads > 0);

        vm.ServersText = "ShadowReapers*\r\n  65.109.30.115:*  \r\n\r\n";
        Assert.True(vm.IsDirty);
        vm.SaveCommand.Execute(null);
        Assert.Equal(["ShadowReapers*", "65.109.30.115:*"], ws.Store.TryLoad("server-ShadowReapers")!.Servers);
    }

    [Fact]
    public void Shows_the_server_and_marks_the_active_server_profile()
    {
        using var ws = new Workspace();
        ws.SaveTestJet();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var runtime = new FakeRuntime { DcsAircraft = "TestJet" };
        var vm = Create(ws, new FakeDialogs(), runtime);
        Assert.False(vm.HasServer);

        runtime.ActiveServerProfiles = ["server-Reapers"];
        runtime.RaiseSession(Reapers);
        runtime.ReloadProfileAsync();

        Assert.Equal($"Server · {Reapers.Server}", vm.ServerStatus);
        Assert.Equal("Profile · TestJet", vm.ActiveProfileText); // the green dot in the list shows the server profile
        Assert.True(vm.Profiles.Single(p => p.Name == "server-Reapers").IsActive);
        Assert.False(vm.Profiles.Single(p => p.Name == "common").IsActive);

        runtime.ActiveServerProfiles = [];
        runtime.RaiseSession(null);
        runtime.ReloadProfileAsync();
        Assert.False(vm.HasServer);
        Assert.False(vm.Profiles.Single(p => p.Name == "server-Reapers").IsActive);
    }

    [Fact]
    public void Pinning_a_server_profile_tells_the_runtime_and_the_app()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var runtime = new FakeRuntime { DcsAircraft = "TestJet" };
        var vm = Create(ws, new FakeDialogs(), runtime);
        string? remembered = "unset";
        vm.ServerOverrideChanged += p => remembered = p;

        vm.SelectedServerOverride = "Reapers";
        Assert.Equal("server-Reapers", runtime.ServerOverride);
        Assert.Equal("server-Reapers", remembered);

        vm.SelectedServerOverride = MainViewModel.AutoProfile;
        Assert.Null(runtime.ServerOverride);
        Assert.Null(remembered);
    }

    [Fact]
    public void New_server_profile_name_matches_its_file_when_the_server_name_has_odd_characters()
    {
        using var ws = new Workspace();
        var dialogs = new FakeDialogs();
        dialogs.PromptAnswers.Enqueue("*Fox3: PvP/PvE*");
        var vm = Create(ws, dialogs);

        vm.NewServerProfileCommand.Execute(null);

        Assert.Equal("server-Fox3_ PvP_PvE", vm.SelectedProfile!.Name);
        Assert.Equal(["*Fox3: PvP/PvE*"], ws.Store.TryLoad(vm.SelectedProfile.Name)!.Servers);
    }

    [Fact]
    public void Deleting_the_pinned_server_profile_unpins_it_and_reloads()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var dialogs = new FakeDialogs();
        var runtime = new FakeRuntime { DcsAircraft = "TestJet" };
        var vm = Create(ws, dialogs, runtime);
        vm.SelectedServerOverride = "Reapers";
        var reloads = runtime.Reloads;

        dialogs.ConfirmAnswers.Enqueue(true);
        vm.DeleteProfileCommand.Execute(vm.Profiles.Single(p => p.IsServer));

        Assert.Null(runtime.ServerOverride);
        Assert.Equal(MainViewModel.AutoProfile, vm.SelectedServerOverride);
        Assert.Equal(["Auto"], vm.ServerOverrideOptions);
        Assert.True(runtime.Reloads > reloads);
    }

    [Fact]
    public void Deleting_an_active_server_profile_reloads()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var dialogs = new FakeDialogs();
        var runtime = new FakeRuntime { DcsAircraft = "TestJet", ActiveServerProfiles = ["server-Reapers"] };
        var vm = Create(ws, dialogs, runtime);
        var reloads = runtime.Reloads;

        dialogs.ConfirmAnswers.Enqueue(true);
        vm.DeleteProfileCommand.Execute(vm.Profiles.Single(p => p.IsServer));

        Assert.Equal(reloads + 1, runtime.Reloads);
    }

    [Fact]
    public void Renaming_a_server_profile_cleans_the_name_and_keeps_its_servers()
    {
        using var ws = new Workspace();
        ws.SaveTestJet();
        ws.Store.Save(new Profile { Aircraft = "server-Fox3_ PvP_PvE", Servers = ["*Fox3: PvP/PvE*"] });
        var dialogs = new FakeDialogs();
        var vm = Create(ws, dialogs);
        Assert.False(vm.RenameProfileCommand.CanExecute(vm.Profiles.Single(p => p.Name == "TestJet")));
        Assert.False(vm.RenameProfileCommand.CanExecute(vm.Profiles.Single(p => p.Name == "common")));

        var item = vm.Profiles.Single(p => p.IsServer);
        Assert.True(vm.RenameProfileCommand.CanExecute(item));
        dialogs.PromptAnswers.Enqueue("  [Fox3] | PvP ★ PvE  ");
        vm.RenameProfileCommand.Execute(item);

        Assert.Equal("Fox3_ PvP_PvE", dialogs.LastInitial);
        Assert.Equal(["server-Fox3 PvP PvE"], ws.Store.ListServerProfiles());
        Assert.Equal(["*Fox3: PvP/PvE*"], ws.Store.TryLoad("server-Fox3 PvP PvE")!.Servers);
        Assert.Contains(vm.Profiles, p => p.Name == "server-Fox3 PvP PvE");
        Assert.Equal(["Auto", "Fox3 PvP PvE"], vm.ServerOverrideOptions);
    }

    [Fact]
    public void A_renamed_server_profile_still_turns_on_for_its_server()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var dialogs = new FakeDialogs();
        var vm = Create(ws, dialogs);

        dialogs.PromptAnswers.Enqueue("SR Modern");
        vm.RenameProfileCommand.Execute(vm.Profiles.Single(p => p.IsServer));

        Assert.Equal(["server-SR Modern"], ws.Store.MatchingServerProfiles(Reapers).Select(p => p.Aircraft));
    }

    [Fact]
    public void Renaming_the_pinned_server_profile_moves_the_pin()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var dialogs = new FakeDialogs();
        var runtime = new FakeRuntime { DcsAircraft = "TestJet" };
        var vm = Create(ws, dialogs, runtime);
        vm.SelectedServerOverride = "Reapers";
        string? remembered = null;
        vm.ServerOverrideChanged += p => remembered = p;

        dialogs.PromptAnswers.Enqueue("Shadow Reapers");
        vm.RenameProfileCommand.Execute(vm.Profiles.Single(p => p.IsServer));

        Assert.Equal("Shadow Reapers", vm.SelectedServerOverride);
        Assert.Equal(["Auto", "Shadow Reapers"], vm.ServerOverrideOptions);
        Assert.Equal("server-Shadow Reapers", runtime.ServerOverride);
        Assert.Equal("server-Shadow Reapers", remembered);
    }

    [Fact]
    public void Renaming_the_selected_server_profile_keeps_it_selected_with_its_edits()
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Reapers", Servers = ["ShadowReapers*"] });
        var dialogs = new FakeDialogs();
        var vm = Create(ws, dialogs);
        vm.SelectedProfile = vm.Profiles.Single(p => p.IsServer);
        vm.ServersText = "ShadowReapers*\n65.109.30.115:*";

        dialogs.PromptAnswers.Enqueue("Reapers PvE");
        dialogs.ConfirmOrCancelAnswers.Enqueue(true); // save first
        vm.RenameProfileCommand.Execute(null);

        Assert.Equal("server-Reapers PvE", vm.SelectedProfile!.Name);
        Assert.False(vm.IsDirty);
        Assert.Equal(["ShadowReapers*", "65.109.30.115:*"], ws.Store.TryLoad("server-Reapers PvE")!.Servers);
        Assert.False(ws.Store.Exists("server-Reapers"));
    }

    [Theory]
    [InlineData("Alpha")] // taken
    [InlineData("[*|*]")] // nothing left
    [InlineData(null)] // cancelled
    public void Rename_changes_nothing_when_the_name_is_taken_empty_or_cancelled(string? answer)
    {
        using var ws = new Workspace();
        ws.Store.Save(new Profile { Aircraft = "server-Alpha", Servers = ["Alpha"] });
        ws.Store.Save(new Profile { Aircraft = "server-Bravo", Servers = ["Bravo"] });
        var dialogs = new FakeDialogs();
        var vm = Create(ws, dialogs);

        dialogs.PromptAnswers.Enqueue(answer);
        vm.RenameProfileCommand.Execute(vm.Profiles.Single(p => p.Name == "server-Bravo"));

        Assert.Equal(["server-Alpha", "server-Bravo"], ws.Store.ListServerProfiles());
        Assert.Equal(["Bravo"], ws.Store.TryLoad("server-Bravo")!.Servers);
    }

    [Fact]
    public void Settings_install_and_remove_the_hook()
    {
        using var ws = new Workspace();
        var savedGames = Path.Combine(ws.Root, "Saved Games");
        Directory.CreateDirectory(Path.Combine(savedGames, "DCS"));
        var settings = new SettingsViewModel(new AppSettings(), hook: new DcsHookInstaller(7790, savedGames));

        Assert.StartsWith("Not installed", settings.HookStatus);
        Assert.True(settings.InstallHookCommand.CanExecute(null));
        Assert.False(settings.RemoveHookCommand.CanExecute(null));

        settings.InstallHookCommand.Execute(null);
        Assert.StartsWith("Installed", settings.HookStatus);
        Assert.True(File.Exists(Path.Combine(savedGames, "DCS", "Scripts", "Hooks", DcsHookInstaller.FileName)));
        Assert.False(settings.InstallHookCommand.CanExecute(null));

        settings.RemoveHookCommand.Execute(null);
        Assert.StartsWith("Not installed", settings.HookStatus);
    }
}
