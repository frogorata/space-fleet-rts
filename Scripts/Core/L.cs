using Godot;
using System;
using System.Globalization;
using System.Text.Json;

namespace SpaceFleet;

// Russian source text serves as the key. User-entered text is never used as a format string.
internal static class L
{
    public static string Language { get; private set; } = "en";
    public static void SetLanguage(string language)
    {
        Language = language == "ru" ? "ru" : "en";
        TranslationServer.SetLocale(Language);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(Language == "ru" ? "ru-RU" : "en-US");
    }

    public static string T(string key) =>
        Language == "en" && English.Text.TryGetValue(key,out var text) ? text : key;

    public static string F(string key,params object[] args) => string.Format(T(key),args);

    // Keep template and arguments separate across RPCs and snapshots. The receiver chooses the language.
    public static string Message(string key,params object[] args)
    {
        var fields = new string[args.Length + 1];
        fields[0] = key;
        for (int i = 0; i < args.Length; i++)
            fields[i+1] = args[i] is Blueprint design
                ? (BlueprintLibrary.IsStock(design) ? design.Name : "=" + design.Name)
                : Convert.ToString(args[i],CultureInfo.InvariantCulture) ?? "";
        return JsonSerializer.Serialize(fields);
    }

    public static string ReadMessage(string value)
    {
        if (!value.StartsWith('[')) return T(value);
        try
        {
            var fields = JsonSerializer.Deserialize<string[]>(value);
            if (fields == null || fields.Length < 2 || fields.Length > 8 || fields[0] == null ||
                !English.Text.ContainsKey(fields[0])) return "";
            string key = fields[0];
            var args = new object[fields.Length-1];
            for (int i = 0; i < args.Length; i++)
            {
                string field = fields[i+1] ?? "";
                if (key.Contains("{" + i + ":") && double.TryParse(field,NumberStyles.Float,CultureInfo.InvariantCulture,out double n))
                    args[i] = n;
                else args[i] = field.StartsWith('=') ? field[1..] : T(field);
            }
            return F(key,args);
        }
        catch (JsonException) { return ""; }
        catch (FormatException) { return ""; }
    }
}
