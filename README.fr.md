# Terminal Hacker

🇬🇧 [English version](README.md)

![Les 6 thèmes de Terminal Hacker](docs/screenshots/themes-grid.png)

Studio de thèmes pour Windows Terminal : choisis un thème, ajuste ses couleurs et son image de fond avec un aperçu en
direct, applique-le d'un clic. Un bouton remet le terminal exactement comme avant.

## Téléchargement

Télécharge `TerminalHacker.exe` dans la dernière version de la page
[Releases](https://github.com/SnapDofus/windows-terminal-themes/releases/latest), puis double-clique dessus.
L'exe est autonome : rien à installer, fonctionne sur tout Windows 10/11 64 bits.

> Au premier lancement, Windows peut afficher « Windows a protégé votre ordinateur » (l'exe n'est pas signé) :
> clique sur « Informations complémentaires » puis « Exécuter quand même ».

## Utilisation

- **Galerie** (à gauche) : 6 thèmes intégrés + tes thèmes perso.
- **Éditeur** (à droite) : nom, image (import avec détourage automatique du fond sombre), zoom, position, opacité,
  seuil de détourage, opacité de la fenêtre, 20 couleurs du terminal, 8 couleurs du prompt.
- **Appliquer au terminal** : installe si besoin Windows Terminal, Oh My Posh et la police CaskaydiaCove Nerd Font
  (connexion Internet requise), puis applique le thème.
- **Restaurer le terminal d'origine** : remet `settings.json`, les profils PowerShell et la politique d'exécution comme
  avant la première application.
- **Exporter / Importer** : partage un thème sous forme de fichier `.ththeme`.

Ligne de commande (journal dans `%TEMP%\terminal-hacker.log`) :

```
TerminalHacker.exe --list
TerminalHacker.exe --apply <id>
TerminalHacker.exe --restore
TerminalHacker.exe --show <id>        ouvre la fenêtre sur ce thème
... --test <dossier>                  travaille sur un faux settings.json dans <dossier>
```

## Où sont les fichiers

| Quoi | Où |
| --- | --- |
| Thèmes perso | `%LOCALAPPDATA%\TerminalHacker\themes\<id>\` |
| Image de fond appliquée | `%LOCALAPPDATA%\TerminalHacker\current\bg-*.png` |
| État + sauvegardes de settings.json | `%LOCALAPPDATA%\TerminalHacker\state.json`, `sauvegardes\` |
| Prompt Oh My Posh | `~\.config\oh-my-posh\terminal-hacker.omp.json` |

## Développement

```
dotnet test                                   # 10 tests
dotnet run --project src\TerminalHacker.App
dotnet publish src\TerminalHacker.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
```

- `src/TerminalHacker.Core` : modèle de thème, magasin de thèmes, détourage d'image, génération du prompt,
  modification de Windows Terminal / PowerShell.
- `src/TerminalHacker.App` : interface WPF.
- `res/themes/<id>/` : thèmes intégrés (`theme.json` + image), embarqués dans l'exe.
  `python tools/make_themes.py res/themes` régénère les `theme.json` et l'image Matrix.
- `legacy/` : la v1 (WinForms, un seul thème).

## Licence et crédits

- Code sous licence [MIT](LICENSE).
- Jeu de couleurs « Aurelia » et disposition du prompt « purple-man » adaptés de
  [mobilemancer/windows-terminal-aurelia](https://github.com/mobilemancer/windows-terminal-aurelia) (MIT).
- **Images** : l'image du thème Matrix vert est générée par `tools/make_themes.py`. Les images des thèmes Hacker violet,
  Bleu océan, Cyberpunk néon, Rouge sombre et Joker électrique ont été trouvées sur Pinterest et appartiennent à leurs
  auteurs respectifs (personnages © leurs ayant droits). Elles ne sont pas couvertes par la licence MIT.
  Si tu es l'auteur de l'une d'elles et souhaites qu'elle soit retirée ou créditée, ouvre une issue.
