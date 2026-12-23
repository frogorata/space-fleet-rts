using Godot;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SpaceFleet;

// Format 1 deliberately accepts data only. Neither paths nor executable code come from the manifest.
internal sealed class ModelPack
{
    internal const int Format = 1;
    internal static readonly Color TemplateTeam = new("ff00ff");
    public static readonly ModelPack Stock = new();
    public static ModelPack Active { get; private set; } = Stock;
    public static string Root { get; } = ProjectSettings.GlobalizePath(OS.GetCmdlineUserArgs().Contains("--model-test")
        ? "user://test-models" : "user://mods");
    private sealed record Layer(byte[] Rgba,int Width);
    private readonly Dictionary<SpriteSlot,Layer> _layers = new();
    public int Count => _layers.Count;
    public bool Contains(SpriteSlot slot) => _layers.ContainsKey(slot);
    public bool Joined(SpriteSlot slot) => _layers.TryGetValue(slot,out var layer) ? layer.Width>slot.Size.X : slot.Grid>1;

    // Markers are the same three paints and four bevel shades used by ModulePainter.
    internal static (Color Face,Color Rim,Color Shade) Paints(Color team)
        => (team.Lightened(.11f),team.Lightened(.53f),team.Darkened(.45f));
    private static IEnumerable<Color> Shades(Color team)
    {
        var (face,rim,shade)=Paints(team);
        foreach (var paint in new[]{face,rim,shade})
        {
            yield return paint;
            yield return paint.Lightened(.46f);
            yield return paint.Lightened(.23f);
            yield return paint.Darkened(.44f);
            yield return paint.Darkened(.24f);
        }
    }
    private static readonly uint[] Markers = Shades(TemplateTeam).Select(c=>c.ToRgba32()>>8).ToArray();
    public static IEnumerable<string> TeamColors => Markers.Select(rgb=>$"#{rgb:X6}");
    private readonly Dictionary<uint,Dictionary<uint,uint>> _colors = new();
    private Dictionary<uint,uint> ColorsFor(Color team)
    {
        if (!_colors.TryGetValue(team.ToRgba32(),out var colors))
        {
            colors = new();
            int i=0;
            foreach (var color in Shades(team)) colors[Markers[i++]]=color.ToRgba32()>>8;
            _colors[team.ToRgba32()]=colors;
        }
        return colors;
    }

    // Only called while baking an atlas or thumbnail, never in the combat draw loop.
    internal bool Stamp(SpriteSlot slot,byte[] buffer,int stride,Color team,Vector2I origin,int mask=0)
    {
        if (!_layers.TryGetValue(slot,out var layer)) return false;
        int w=slot.Size.X,h=slot.Size.Y;
        var colors=ColorsFor(team);
        var source=layer.Rgba;
        int offset=layer.Width==w ? 0 : (mask/4*h*layer.Width+mask%4*w)*4;
        for (int y=0;y<h;y++)
        for (int x=0;x<w;x++)
        {
            int p=offset+(y*layer.Width+x)*4;
            if (source[p+3]==0) continue;
            int dx=origin.X+x,dy=origin.Y+y;
            if (dx<0 || dx>=stride || dy<0 || dy>=buffer.Length/(4*stride)) continue;
            int q=(dy*stride+dx)*4;
            uint rgb=(uint)(source[p]<<16 | source[p+1]<<8 | source[p+2]);
            if (colors.TryGetValue(rgb,out uint paint)) rgb=paint;
            buffer[q]=(byte)(rgb>>16); buffer[q+1]=(byte)(rgb>>8); buffer[q+2]=(byte)rgb;
            buffer[q+3]=source[p+3];
        }
        return true;
    }

    private static bool ValidName(string name) => name.Length is >0 and <=80 && name==name.Trim() &&
        !name.EndsWith('.') && name.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
        !name.Contains('/') && !name.Contains('\\') && !name.Contains(':');
    public static string[] Names()
    {
        Directory.CreateDirectory(Root);
        return Directory.EnumerateDirectories(Root).Select(dir=>Path.GetFileName(dir))
            .Where(ValidName).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static Layer ReadLayer(string file,SpriteSlot slot)
    {
        using var stream=File.OpenRead(file);
        if (stream.Length is <33 or >524288) throw new InvalidDataException();
        var png=new byte[stream.Length];
        stream.ReadExactly(png);
        if (!png.AsSpan(0,8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ||
            !png.AsSpan(12,4).SequenceEqual("IHDR"u8)) throw new InvalidDataException();
        var size=new Vector2I(BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)),
            BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
        if (size!=slot.Size && size!=slot.SheetSize) throw new InvalidDataException();
        using var image=new Image();
        if (image.LoadPngFromBuffer(png)!=Error.Ok || image.GetSize()!=size) throw new InvalidDataException();
        image.Convert(Image.Format.Rgba8);
        return new Layer(image.GetData(),size.X);
    }

    public static bool TryLoad(string name,out ModelPack pack,out string error)
    {
        pack=Stock;
        error="";
        if (name=="") return true;
        error=L.T("Нужен файл pack.json с версией формата 1.");
        if (!ValidName(name)) return false;
        try
        {
            var dir=Path.Combine(Root,name);
            var manifest=Path.Combine(dir,"pack.json");
            if (!File.Exists(manifest) || new FileInfo(manifest).Length>4096) return false;
            using var json=JsonDocument.Parse(File.ReadAllText(manifest));
            if (json.RootElement.ValueKind!=JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("format",out var version) ||
                version.ValueKind!=JsonValueKind.Number || !version.TryGetInt32(out int id) || id!=Format) return false;
            var candidate=new ModelPack();
            foreach (var slot in SpriteCatalog.All)
            {
                string file=Path.Combine(dir,slot.Path);
                if (!File.Exists(file)) continue;
                string dimensions=$"{slot.Size.X}×{slot.Size.Y}";
                if (slot.Grid>1) dimensions+=$" / {slot.SheetSize.X}×{slot.SheetSize.Y}";
                error=L.F("{0} · нужен PNG {1} пикс., до 512 КБ.",slot.Path,dimensions);
                candidate._layers[slot]=ReadLayer(file,slot);
            }
            if (candidate.Count==0)
            {
                error=L.T("Нет известных PNG. Проверьте имена файлов и папок.");
                return false;
            }
            pack=candidate;
            error="";
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        { return false; }
    }

    public static void Activate(string name)
    {
        if (!TryLoad(name,out var pack,out var error))
            GD.PushWarning($"Model pack '{name}': {error}");
        Active=pack;
    }

    // A fresh folder for each request. An unfinished export never has a valid manifest.
    public static string CreateKit()
    {
        Directory.CreateDirectory(Root);
        string name="Studio";
        for (int n=2;Directory.Exists(Path.Combine(Root,name)) || File.Exists(Path.Combine(Root,name));n++)
            name=$"Studio-{n}";
        string dir=Path.Combine(Root,name);
        foreach (var folder in new[]{"ships","heads","stations","far"}) Directory.CreateDirectory(Path.Combine(dir,folder));
        foreach (var slot in SpriteCatalog.Main)
        {
            using var sheet=Image.CreateEmpty(slot.SheetSize.X,slot.SheetSize.Y,false,Image.Format.Rgba8);
            for (int i=0;i<slot.Grid*slot.Grid;i++)
            {
                using var tile=SpriteCatalog.Render(slot,Stock,TemplateTeam,i);
                sheet.BlitRect(tile,new Rect2I(Vector2I.Zero,slot.Size),new Vector2I(i%slot.Grid*slot.Size.X,i/slot.Grid*slot.Size.Y));
            }
            if (sheet.SavePng(Path.Combine(dir,slot.Path))!=Error.Ok) throw new IOException(slot.Path);
        }
        var reference=new {
            teamColors=TeamColors,
            layers=SpriteCatalog.All.Select(s=>new { file=s.Path, width=s.Size.X, height=s.Size.Y, grid=s.Grid })
        };
        File.WriteAllText(Path.Combine(dir,"catalog.json"),JsonSerializer.Serialize(reference,new JsonSerializerOptions{WriteIndented=true}));
        var swatches=Markers.Select(c=>$"{c>>16} {(c>>8)&255} {c&255}  #{c:X6}");
        File.WriteAllLines(Path.Combine(dir,"team.gpl"),new[]{"GIMP Palette","Name: Space Fleet RTS","Columns: 5","#"}.Concat(swatches));
        File.WriteAllText(Path.Combine(dir,"pack.json"),JsonSerializer.Serialize(new { format=Format }));
        return name;
    }
}
