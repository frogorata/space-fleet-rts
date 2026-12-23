using Godot;
using System;
using System.IO;
using System.Linq;

namespace SpaceFleet;

internal static class ModelChecks
{
    internal static void Run(Action<bool,string> check)
    {
        string name=ModelPack.CreateKit();
        var dir=Path.Combine(ModelPack.Root,name);
        check(ModelPack.TryLoad(name,out var kit,out var reason) && kit.Count==SpriteCatalog.Main.Count(),
            $"all template files load {reason}");
        foreach (var slot in SpriteCatalog.Main)
        {
            for (int mask=0;mask<slot.Grid*slot.Grid;mask++)
            {
                var team=mask%2==0 ? ModuleCatalog.Red : ModuleCatalog.Blue;
                using var original=SpriteCatalog.Render(slot,ModelPack.Stock,team,mask);
                using var loaded=SpriteCatalog.Render(slot,kit,team,mask);
                if (!original.GetData().SequenceEqual(loaded.GetData()))
                    throw new InvalidOperationException($"Template differs at {slot.Path}, mask {mask}");
            }
        }
        check(true,"all ship and station layers reproduce stock pixels and hull connections");
        check(!ModelPack.TryLoad("../"+name,out _,out _),"only a single folder name is accepted");
        var hull=SpriteCatalog.Bodies[ModuleKind.Hull];
        void Paint(string path,int size,Color color)
        {
            using var png=Image.CreateEmpty(size,size,false,Image.Format.Rgba8);
            png.Fill(color);
            if (png.SavePng(Path.Combine(dir,path))!=Error.Ok) throw new IOException(path);
        }
        Paint(hull.Path,17,Colors.White);
        check(!ModelPack.TryLoad(name,out var fallback,out var error) && fallback==ModelPack.Stock &&
            error.Contains(hull.Path),"invalid PNG dimensions reject the whole candidate with the file name");
        var ink=new Color("a16239");
        Paint(hull.Path,16,ink);
        check(ModelPack.TryLoad(name,out var single,out _),"one tile may replace the whole join sheet");
        using var joined=SpriteCatalog.Render(hull,single,ModuleCatalog.Red,15);
        var far=SpriteCatalog.Far[ModuleKind.Hull];
        using var distant=SpriteCatalog.Render(far,single,ModuleCatalog.Blue,5);
        check(joined.GetPixel(2,2).ToRgba32()==ink.ToRgba32() && distant.GetData().SequenceEqual(joined.GetData()),
            "ordinary pixels retain color, absent far artwork inherits the near sprite");
        Paint(far.Path,16,Colors.Black);
        check(ModelPack.TryLoad(name,out var custom,out _),"optional distant sprite loads");
        using var separate=SpriteCatalog.Render(far,custom,ModuleCatalog.Blue,5);
        check(separate.GetPixel(2,2)==Colors.Black,"far override wins at low detail");
        File.WriteAllText(Path.Combine(dir,"pack.json"),"{\"format\":99}");
        check(!ModelPack.TryLoad(name,out _,out _),"unknown format cannot be activated");
    }
}
