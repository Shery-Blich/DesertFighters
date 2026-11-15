# DesertFighters

A 2D auto-battler in the style of Super Auto Pets, built in Unity (URP, PC + mobile). Two teams fight, only the front units attack, and everything else happens through ability triggers defined in JSON.

## Where to start

| You are | Read |
|---|---|
| A human developer joining the project | [ONBOARDING.md](ONBOARDING.md) |
| An AI agent (Claude, Gemini, etc.) | [AGENTS.md](AGENTS.md) first, then only the section you need of [ARCHITECTURE.md](ARCHITECTURE.md). AI agents must not open `ONBOARDING.md`. |
| Anyone who needs the details (diagrams, battle algorithm, step rules) | [ARCHITECTURE.md](ARCHITECTURE.md) |

## What the team is working on

Tasks and priorities are managed in ClickUp: [DesertFighters board](https://app.clickup.com/90182930599/v/b/li/901820036648)

## Unity Smart Merge (one-time setup per machine)

Scene and prefab files are merged object by object, so edits to different objects in the same `.unity` or `.prefab` file don't conflict. The repo's `.gitattributes` already routes Unity YAML files to this driver; each machine still needs the driver registered once. Run these from the repo root, replacing `<version>` with the editor version in `ProjectSettings/ProjectVersion.txt`:

```
git config merge.unityyamlmerge.name "Unity SmartMerge (UnityYamlMerge)"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/<version>/Editor/Data/Tools/UnityYAMLMerge.exe' merge -h -p --force %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
```

Every teammate, including the tech artist, must run these once. Check with `git config --get-regexp unityyamlmerge`.
