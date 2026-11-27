using TerminalHacker.Core.Models;

namespace TerminalHacker.Core.Prompt;

/// <summary>Génère la configuration Oh My Posh (même disposition que le thème « purple-man ») aux couleurs d'un thème.</summary>
public static class PromptBuilder
{
    const string Template = """
{
  "$schema": "https://raw.githubusercontent.com/JanDeDobbeleer/oh-my-posh/main/themes/schema.json",
  "version": 3,
  "final_space": true,
  "console_title_template": "{{ .Shell }} in {{ .Folder }}",
  "blocks": [
    {
      "type": "prompt",
      "alignment": "left",
      "segments": [
        { "type": "text", "style": "plain", "foreground": "%BR%", "template": "╭[" },
        { "type": "os", "style": "powerline", "powerline_symbol": "", "foreground": "%TX%", "background": "%S1%", "template": " {{ .Icon }} " },
        { "type": "session", "style": "powerline", "powerline_symbol": "", "foreground": "%TX%", "background": "%S2%", "template": " {{ .UserName }}@{{ .HostName }} " },
        { "type": "dotnet", "style": "powerline", "powerline_symbol": "", "foreground": "%TX%", "background": "%S3%", "template": "  {{ .Full }} " },
        { "type": "node", "style": "powerline", "powerline_symbol": "", "foreground": "%TX%", "background": "%S4%", "template": "  {{ .Full }} " },
        { "type": "status", "style": "plain", "foreground": "%TX%", "template": "<%BR%>[x</>{{ if gt .Code 0 }}{{ .Code }}{{ end }}<%BR%>] </>", "options": { "always_enabled": true } }
      ]
    },
    {
      "type": "prompt",
      "alignment": "right",
      "segments": [
        { "type": "root", "style": "plain", "foreground": "%RT%", "template": "<%BR%>[</><%BR%>] </>" },
        { "type": "spotify", "style": "diamond", "leading_diamond": "", "trailing_diamond": "", "foreground": "#ffffff", "background": "#1BD760", "template": " {{ .Icon }}{{ if ne .Status \"stopped\" }}{{ .Artist }} - {{ .Track }}{{ end }} " },
        { "type": "time", "style": "plain", "foreground": "%TM%", "template": "<%BR%>[🕒</>{{ .CurrentDate | date .Format }}<%BR%>] </>" }
      ]
    },
    {
      "type": "prompt",
      "alignment": "left",
      "newline": true,
      "segments": [
        { "type": "text", "style": "plain", "foreground": "%BR%", "template": "╰[" },
        { "type": "path", "style": "powerline", "powerline_symbol": "", "foreground": "%TX%", "background": "%S1%", "template": " 📁 {{ .Path }} ", "options": { "style": "folder" } },
        { "type": "git", "style": "powerline", "powerline_symbol": "", "foreground": "%TX%", "background": "%S2%", "template": " {{ .UpstreamIcon }}{{ .HEAD }}{{ if .Working.Changed }}  {{ .Working.String }}{{ end }}{{ if .Staging.Changed }}  {{ .Staging.String }}{{ end }}{{ if gt .StashCount 0 }}  {{ .StashCount }}{{ end }} ", "options": { "fetch_stash_count": true, "fetch_upstream_icon": true } }
      ]
    }
  ]
}
""";

    public static string Build(PromptColors c) => Template
        .Replace("%BR%", c.Brackets)
        .Replace("%S1%", c.Segment1)
        .Replace("%S2%", c.Segment2)
        .Replace("%S3%", c.Segment3)
        .Replace("%S4%", c.Segment4)
        .Replace("%TX%", c.Text)
        .Replace("%TM%", c.Time)
        .Replace("%RT%", c.Root);
}
