using System;
using System.IO;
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
        return "(() => {\n'use strict';\nconst panelStyles = " + style + ";\n" + Read("cue-rules.js") + "\n" + Read("cues.js") + "\nreturn " + Read("panel.js").Trim() + ";\n})()";
    }
}
