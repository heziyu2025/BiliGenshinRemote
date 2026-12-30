using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

// Keep scripts inside the executable. Never evaluate files from the working directory.
internal static class PanelScripts
{
    private static string Read(string name)
    {
        using (var input = typeof(PanelScripts).Assembly.GetManifestResourceStream(name))
        {
            if (input == null)
                throw new InvalidDataException("Missing panel resource: " + name);
            using (var reader = new StreamReader(input))
                return reader.ReadToEnd();
        }
    }

    public static string Build()
    {
        var style = new JavaScriptSerializer().Serialize(Read("panel.css"));
        var authors = new JavaScriptSerializer().Serialize(GameRegistry.Current.Options.creators.Where(c => c.enabled).Select(c => c.uid).ToArray());
        return "(() => {\n'use strict';\nconst initialCreators = " + authors + ";\nconst panelStyles = " + style + ";\n" + Read("cue-rules.js") + "\n" + Read("cues.js") + "\n" + Read("support.js") + "\nreturn " + Read("panel.js").Trim() + ";\n})()";
    }
}
