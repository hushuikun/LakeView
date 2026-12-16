using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// The preference affects labels only. Keep the system culture for parsing,
// numeric formatting and save data, and read the same choice on worker threads.
internal static class Ui
{
    internal static readonly string[] Codes = { "auto", "zh-CN", "zh-TW", "en-US" };
    private static volatile string choice = "auto";
    internal static string Choice { get { return choice; } }
    internal static int Column
    {
        get
        {
            string name = choice;
            if (name == "auto") name = CultureInfo.CurrentUICulture.Name;
            const StringComparison ci=StringComparison.OrdinalIgnoreCase;
            if (!name.StartsWith("zh",ci)) return 2;
            return name.IndexOf("hant",ci)>=0 || name.EndsWith("-tw",ci) ||
                name.EndsWith("-hk",ci) || name.EndsWith("-mo",ci) ? 1 : 0;
        }
    }
    internal static bool Chinese { get { return Column != 2; } }
    private static bool Traditional { get { return Column == 1; } }
    internal static string FontName { get { return Chinese ? (Traditional ? "Microsoft JhengHei UI" : "Microsoft YaHei UI") : "Segoe UI"; } }
    internal static CultureInfo Culture { get { return CultureInfo.GetCultureInfo(Codes[Column+1]); } }

    internal static void Load(string folder)
    {
        choice = "auto";
        try
        {
            string file = Path.Combine(folder,"language.txt");
            if (!File.Exists(file)) return;
            string code = File.ReadAllText(file).Trim();
            if (Array.IndexOf(Codes,code)>=0) choice=code;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static bool Select(string folder,string code)
    {
        if (Array.IndexOf(Codes,code)<0) return false;
        if (folder!=null)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string file=Path.Combine(folder,"language.txt");
                File.WriteAllText(file+".next",code);
                if (File.Exists(file)) File.Replace(file+".next",file,null);
                else File.Move(file+".next",file);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        choice=code;
        return true;
    }

    private static readonly Dictionary<string,string[][]> labels=Read();
    private static Dictionary<string,string[][]> Read()
    {
        var table=new Dictionary<string,string[][]>();
        using(var stream=typeof(Ui).Assembly.GetManifestResourceStream("ui.tsv"))
        using(var reader=new StreamReader(stream))
        {
            string line;
            while ((line=reader.ReadLine())!=null)
            {
                if(line.Length==0 || line[0]=='#') continue;
                var fields=line.Replace(@"\n","\n").Replace(@"\s"," ").Split('\t');
                if(fields.Length!=4) throw new InvalidDataException(fields[0]);
                var values=new string[3][];
                for(int i=0;i<3;i++)
                {
                    values[i]=fields[i+1].Split('|');
                    if(values[i].Length!=values[0].Length || Array.IndexOf(values[i],"")>=0)
                        throw new InvalidDataException(fields[0]);
                }
                table.Add(fields[0],values);
            }
        }
        return table;
    }
    internal static string[] Group(string key) { return labels[key][Column]; }
    internal static string S(string key) { return Group(key)[0]; }
    internal static string F(string key, params object[] args) { return String.Format(S(key),args); }

    // Prior releases stored translated descriptions rather than identifiers.
    internal static string Translate(string key,string value)
    {
        foreach(var group in labels[key])
        {
            int index=Array.IndexOf(group,value);
            if(index>=0) return Group(key)[index];
        }
        return value;
    }

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    private static extern int LCMapStringW(uint locale, uint flags, string source, int count, StringBuilder dest, int length);
    internal static string LocalName(string text)
    {
        if (!Traditional || String.IsNullOrEmpty(text)) return text;
        var result = new StringBuilder(text.Length*2+2);
        return LCMapStringW(0x0404,0x04000000,text,-1,result,result.Capacity)>0 ? result.ToString() : text;
    }
}
