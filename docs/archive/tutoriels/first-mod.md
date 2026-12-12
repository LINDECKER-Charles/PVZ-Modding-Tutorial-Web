# Creating your first mod

In this tutorial, you will create your first PvZ Fusion mod using BepInEx.

This mod will not add a plant yet. It will only display a message in the BepInEx console to make sure everything works.

Before starting, make sure you already installed:

- BepInEx
- CustomizeLib
- Visual Studio
- .NET SDK

# Creating the project

Open Visual Studio and create a new project.

Choose **Class Library** as the project type.

Name your project something simple, for example:

`MyFirstPvZFusionMod`

After creating the project, Visual Studio will generate a basic C# project.

This project will be compiled into a DLL file later.

That DLL file will be your mod.

# Adding references

Before writing any code, you need to add some references to your project.

In the Solution Explorer, right-click on **Dependencies** and click **Add Project Reference...**

Then click **Browse** and add the DLL files you need.

For a basic PvZ Fusion mod, you will usually need:

- BepInEx.dll
- UnityEngine.dll

These files can be found in your game folder.

Once the references are added, save the project before continuing.

# Writing the plugin

Now we can write the code of the mod.

Create a new C# file and name it:

`Plugin.cs`

Inside this file, write this code:

```csharp
using BepInEx;

namespace MyFirstPvZFusionMod
{
    [BepInPlugin("auro.pvzfusion.myfirstmod", "My First PvZ Fusion Mod", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            Logger.LogInfo("My first PvZ Fusion mod loaded!");
        }
    }
}
``` 

# Building the mod

Now that the code is written, we can build the project.

In Visual Studio, click:

Build → Build Solution

If everything was configured correctly, Visual Studio should compile the project without errors.

Once the build is complete, a DLL file will be generated.

You can usually find it in:

`bin/Debug`

or

`bin/Release`

depending on your build configuration.

