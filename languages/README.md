# Community translation data

This folder contains **translation data only**. These files do not change ZeroHook's
behavior: no script logic is modified, no runtime translation engine, no polling
timer, and no external-language-folder loading mechanism is introduced.

`zh-CN.json` is a Simplified Chinese string table for ZeroHook v1.4.1. It maps the
exact English UI strings used in `ZeroHook.ps1` to Simplified Chinese text.

## Format

```json
{
  "code": "zh-CN",
  "name": "简体中文 (Simplified Chinese)",
  "source": "ZeroHook v1.4.1",
  "entryCount": 900,
  "strings": {
    "Block Everything": "屏蔽全部",
    "Restore Everything": "全部还原"
  }
}
```

## Intended use

This is provided as a community-contributed resource for anyone who wants to build
a localized fork or tool on top of ZeroHook. A consumer can load the JSON and map
`strings` keys to displayed text however it sees fit. English remains the default
and nothing in the upstream application changes as a result of this file existing.

## Scope and maintenance

- Keys are the exact English strings from ZeroHook v1.4.1.
- Only user-facing text is translated. DLL names, process names, registry paths,
  environment variables, and PowerShell interpolation expressions are preserved.
- When upstream wording changes, only the affected entries need updating.

Licensed under GPL-3.0-only, same as ZeroHook.
