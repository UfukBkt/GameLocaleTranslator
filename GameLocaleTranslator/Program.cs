using GameLocaleTranslator.Models;
using GameLocaleTranslator.Po;
using GameLocaleTranslator.Placeholders;
namespace GameLocaleTranslator;
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if(args.SequenceEqual(new[]{"--offline-smoke"}))
        {
            var directory=Directory.CreateTempSubdirectory("game-locale-smoke-");
            try
            {
                var input=Path.Combine(directory.FullName,"synthetic.po");
                var output=Path.Combine(directory.FullName,"result.po");
                File.WriteAllText(input,"msgctxt \"menu\"\nmsgid \"Hello {name}\"\nmsgstr \"\"\n");
                var handler=new PoFileHandler();var entries=handler.Read(input);
                if(entries.Count!=1)return 10;
                var p=new PlaceholderProtector();var safe=p.Protect(entries[0].MsgId);
                if(safe!="Hello __PH_0__")return 11;
                entries[0].MsgStr=p.Restore("Merhaba __PH_0__");handler.Write(output,entries);
                if(new PoFileHandler().Read(output).Single().MsgStr!="Merhaba {name}")return 12;
                return 0;
            }
            finally { foreach(var f in directory.EnumerateFiles())f.Delete();directory.Delete(); }
        }
        if(args.Length!=0)return 2;
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}