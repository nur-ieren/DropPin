# DropPin

[日本語](README.ja.md)

A Unity Editor extension that simplifies assigning avatars to avatar-related tools.

## Overview

- **Unity Version:** 6000.0.67f1

## Usage

1. Copy the files in this repository to `Assets/nur_ieren/DropPin` in your Unity project.
2. Open the avatar-related tool you want to register.
3. Open `nur_ieren > DropPin` from the Unity menu.
4. Select the tool, edit the display name if necessary, and click **Start learning**.
5. Drag and drop an avatar into the avatar field of the target tool.
6. DropPin detects the changed field and registers the tool. If multiple candidates are found, select the field into which you dropped the avatar.
7. Select the avatar in the Hierarchy, then launch the tool from `GameObject > DropPin`. The avatar will be assigned automatically.

Registering the same tool again overwrites the previous registration.

Registered tools are listed at the bottom of the DropPin window.

## Notes

- Fields that can hold an avatar are GameObject- and component-typed fields and properties (properties need both a getter and a setter). Fields nested up to two levels inside state objects are also searched; nesting that goes through a property is not searched. State objects are recursed into based on their type (Unity/System types, collections, and delegates are not recursed into). Tools that store the avatar in other forms cannot be registered.
- Menu items are added dynamically without recompiling when possible. If dynamic menu registration is unavailable in your Unity version, DropPin falls back to generating a menu script, and the menu appears after recompiling.

## Author

- nur_ieren
- vor_ges

## License

This project is distributed under the [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0) (SPDX: `PolyForm-Noncommercial-1.0.0`).

- Noncommercial use, modification, and redistribution are permitted for personal use, hobbies, research, educational institutions, nonprofit organizations, and public institutions.
- Commercial use, including use for business purposes by companies, is not permitted.
- When redistributing this software, you must include a copy of the license terms (or the URL above) and the following `Required Notice` line.
- This is a source-available license, not an open-source license as defined by the Open Source Initiative (OSI).

`Required Notice: Copyright (C) 2026 vor_ges and nur_ieren`
