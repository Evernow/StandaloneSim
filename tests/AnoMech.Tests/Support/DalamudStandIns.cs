using System.Reflection;
using System.Runtime.CompilerServices;
using Dalamud.Game;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace AnoMech.Tests;

// What Dalamud and the game lend the plugin's windows, so all of them draw outside the game: fonts, icons and
// textures without a look of their own, and the game's sheets without a row.
internal static class DalamudStandIns
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static void Install()
    {
        DalamudServices.Install(nameof(Plugin.TextureProvider), DispatchProxy.Create<ITextureProvider, Anything>());
        // A test's own, with folders to write to, stays.
        if (Plugin.PluginInterface is not Interface)
            DalamudServices.Install(nameof(Plugin.PluginInterface), DispatchProxy.Create<Dalamud.Plugin.IDalamudPluginInterface, Interface>());
        DalamudServices.Install(nameof(Plugin.ObjectTable), DispatchProxy.Create<IObjectTable, DalamudServices.NullService>());
        DalamudServices.Install(nameof(Plugin.Condition), DispatchProxy.Create<ICondition, DalamudServices.NullService>());
        DalamudServices.Install(nameof(Plugin.ClientState), DispatchProxy.Create<IClientState, DalamudServices.NullService>());
        DalamudServices.Install(nameof(Plugin.DataManager), new EmptySheets());
    }

    // Dalamud's own font service, with an icon font nobody loaded: it falls back to ImGui's.
    public static object FontService()
    {
        var dalamud = typeof(Window).Assembly;
        var type = dalamud.GetType("Dalamud.Interface.Internal.InterfaceManager", throwOnError: true)!;
        var fonts = RuntimeHelpers.GetUninitializedObject(type);
        GC.SuppressFinalize(fonts);
        type.GetField("dalamudAtlas", Any)!.SetValue(fonts, DispatchProxy.Create<IFontAtlas, BuiltAtlas>());
        foreach (var handle in type.GetProperties(Any).Where(p => p.Name.EndsWith("FontHandle", StringComparison.Ordinal)))
        {
            var font = RuntimeHelpers.GetUninitializedObject(dalamud.GetType("Dalamud.Interface.ManagedFontAtlas.Internals.DelegateFontHandle", throwOnError: true)!);
            GC.SuppressFinalize(font);
            handle.SetValue(fonts, font);
        }
        return fonts;
    }

    // Answers with a stand-in for whatever it is asked for.
    public class Anything : DispatchProxy
    {
        private const int Pixels = 512;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            var type = method!.ReturnType;
            return type == typeof(void) ? null
                : type.IsInterface ? Create(type, typeof(Anything))
                : type == typeof(int) ? Pixels
                : type.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }

    public class Interface : DispatchProxy
    {
        private readonly object ui = Create(typeof(Dalamud.Interface.IUiBuilder), typeof(Anything));

        protected override object? Invoke(MethodInfo? method, object?[]? args)
            => method!.Name == "get_UiBuilder" ? ui
                : method.Name == "get_AssemblyLocation" ? new FileInfo(typeof(Plugin).Assembly.Location)
                : method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
    }

    public class BuiltAtlas : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
            => method!.Name == $"get_{nameof(IFontAtlas.HasBuiltAtlas)}" ? true
                : method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
    }

    private sealed class EmptySheets : IDataManager
    {
        private static readonly RawExcelSheet Raw = Empty();

        public ClientLanguage Language => ClientLanguage.English;
        public GameData GameData => null!;
        public ExcelModule Excel => null!;
        public bool HasModifiedGameDataFiles => false;
        public ExcelSheet<T> GetExcelSheet<T>(ClientLanguage? language = null, string? name = null) where T : struct, IExcelRow<T> => new(Raw);
        public SubrowExcelSheet<T> GetSubrowExcelSheet<T>(ClientLanguage? language = null, string? name = null) where T : struct, IExcelSubrow<T> => null!;
        public FileResource? GetFile(string path) => null;
        public T? GetFile<T>(string path) where T : FileResource => null;
        public Task<T> GetFileAsync<T>(string path, CancellationToken cancellationToken) where T : FileResource => throw new FileNotFoundException(path);
        public bool FileExists(string path) => false;

        private static RawExcelSheet Empty()
        {
            var sheet = (RawExcelSheet)RuntimeHelpers.GetUninitializedObject(typeof(RawExcelSheet));
            foreach (var field in typeof(RawExcelSheet).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (field.FieldType.IsArray) field.SetValue(sheet, Array.CreateInstance(field.FieldType.GetElementType()!, 0));
                else if (field.FieldType.GetProperty("Empty", BindingFlags.Static | BindingFlags.Public) is { } empty) field.SetValue(sheet, empty.GetValue(null));
            return sheet;
        }
    }
}
