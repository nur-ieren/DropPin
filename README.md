# DropPin

A Unity Editor extension that simplifies assigning avatars to multiple avatar-related tools.

[日本語](README.ja.md)

## Overview

DropPin allows you to register avatar-related tools and automatically assign the currently selected avatar to their avatar fields.

By learning where each tool stores its avatar reference, DropPin lets you launch registered tools directly from the GameObject context menu.

## Requirements

- Unity Editor 2022.3.22f1

## Installation

Copy the C# files into `Assets/nur_ieren/` in your Unity project.

## Usage

1. Open the avatar-related tool you want to register.
2. Open `nur_ieren > DropPin` from the Unity menu.
3. Select the tool and click **Start Learning**.
4. Drag and drop an avatar into the tool's avatar field.
5. DropPin detects the changed field and registers the tool.

Once registered, select an avatar in the Hierarchy and use `GameObject > DropPin` to launch the tool with the avatar assigned automatically.

## License

See [LICENSE](LICENSE).
