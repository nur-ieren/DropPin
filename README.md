# DropPin

A Unity Editor extension that simplifies assigning avatars to multiple avatar-related tools.

[日本語](README.ja.md)

## Overview

DropPin allows you to register avatar-related tools and automatically assign the currently selected avatar to their avatar fields.

By learning where each tool stores its avatar reference, DropPin lets you launch registered tools directly from the GameObject context menu.

## Requirements

- Unity Editor 2022.3.22f1

## Installation

Copy the C# files into `Assets/nur_ieren/DropPin` in your Unity project.

## Usage

1. Open the avatar-related tool you want to register.
2. Open `nur_ieren > DropPin` from the Unity menu.
3. Select the tool, edit the display name if needed, and click **Start learning**.
4. Drag and drop an avatar into the tool's avatar field.
5. DropPin detects the changed field and registers the tool. If multiple candidates are found, select the field you dropped the avatar into.

Registering the same tool again overwrites its previous registration.

Once registered, select an avatar in the Hierarchy and use `GameObject > DropPin` to launch the tool with the avatar assigned automatically.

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
