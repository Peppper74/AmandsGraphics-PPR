using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;

namespace AmandsGraphics.Core;

/// <summary>
/// BepInEx 6 refuses to bind Unity value types (Vector3/Vector4/Color) unless a TOML converter is
/// registered first — a single unregistered entry throws out of Load() and disables the whole plugin.
/// Register these before the first Config.Bind.
/// </summary>
internal static class ConfigConverters
{
    public static void RegisterAll()
    {
        TomlTypeConverter.AddConverter(typeof(Vector3), new TypeConverter
        {
            ConvertToString = (obj, type) =>
            {
                var v = (Vector3)obj;
                return string.Join(",", F(v.x), F(v.y), F(v.z));
            },
            ConvertToObject = (text, type) =>
            {
                var p = Split(text, 3);
                return new Vector3(p[0], p[1], p[2]);
            }
        });

        TomlTypeConverter.AddConverter(typeof(Vector4), new TypeConverter
        {
            ConvertToString = (obj, type) =>
            {
                var v = (Vector4)obj;
                return string.Join(",", F(v.x), F(v.y), F(v.z), F(v.w));
            },
            ConvertToObject = (text, type) =>
            {
                var p = Split(text, 4);
                return new Vector4(p[0], p[1], p[2], p[3]);
            }
        });

        ALog.Info("[ags] config converters registered (Vector3, Vector4)");
    }

    private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static float[] Split(string text, int size)
    {
        var result = new float[size];
        if (string.IsNullOrWhiteSpace(text)) return result;

        var parts = text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < size && i < parts.Length; i++)
            float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out result[i]);

        return result;
    }
}
