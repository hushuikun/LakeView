using System;
using System.IO;
using System.Reflection;

internal static class Bootstrap
{
    [STAThread]
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object source, ResolveEventArgs request) {
            if (new AssemblyName(request.Name).Name != "astronomy") return null;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("astronomy.dll"))
            using (var reader = new BinaryReader(stream))
                return Assembly.Load(reader.ReadBytes((int)stream.Length));
        };
        try
        {
#if CHECKS
            return Checks.Run(args);
#else
            return Wallpaper.Run(args);
#endif
        }
        catch (Exception e)
        {
#if CHECKS
            Console.Error.WriteLine(e);
#else
            System.Windows.Forms.MessageBox.Show(e.Message, Ui.S("app.name"));
#endif
            return 1;
        }
    }
}
