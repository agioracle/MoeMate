using System;
using System.IO;
namespace MoeMate
{
    public static class AtomicFile
    {
        public static void Save(string path,string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp=path+"."+Guid.NewGuid()+".tmp";
            try
            {
                File.WriteAllText(temp,json);
                if (File.Exists(path)) File.Replace(temp,path,path+".bak");
                else File.Move(temp,path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static T Read<T>(string path,Func<string,T> parse,out bool recovered) where T:class,new()
        {
            recovered=false;
            foreach (var p in new[]{path,path+".bak"})
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var state=parse(File.ReadAllText(p));
                    if (state!=null) return state;
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) {}
                recovered=true;
            }
            return new T();
        }
    }
}
