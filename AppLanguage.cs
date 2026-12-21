using System;
using System.Globalization;
using System.IO;

internal static class AppLanguage
{
    internal static readonly string[] Choices={"auto","en","zh-Hans","zh-Hant"};

    internal static string Normalize(string value)
    {
        value=(value??"").Trim();
        foreach(string choice in Choices)
            if(String.Equals(value,choice,StringComparison.OrdinalIgnoreCase))return choice;
        return "auto";
    }

    internal static string Resolve(string preference,CultureInfo windowsLanguage)
    {
        string choice=Normalize(preference);
        if(choice!="auto")return choice;
        string name=windowsLanguage.Name;
        if(name=="zh-HK" || name=="zh-MO" || name=="zh-TW" || name=="zh-CHT" ||
            name=="zh-Hant" || name.StartsWith("zh-Hant-",StringComparison.OrdinalIgnoreCase))
            return "zh-Hant";
        return windowsLanguage.TwoLetterISOLanguageName=="zh" ? "zh-Hans" : "en";
    }

    internal static string Read(string path)
    {
        try{return Normalize(File.ReadAllText(path));}
        catch(IOException){return "auto";}
        catch(UnauthorizedAccessException){return "auto";}
    }

    internal static void Save(string path,string preference)
    {
        string value=Normalize(preference);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temporary,value);
            if(File.Exists(path))File.Replace(temporary,path,null);
            else File.Move(temporary,path);
        }finally{
            if(File.Exists(temporary))File.Delete(temporary);
        }
    }

    internal static string Text(string language,string en,string simplified,string traditional)
    {
        if(language=="zh-Hans")return simplified;
        if(language=="zh-Hant")return traditional;
        return en;
    }
}

internal sealed class UserFacingException : Exception
{
    internal UserFacingException(string message) : base(message){}
}
