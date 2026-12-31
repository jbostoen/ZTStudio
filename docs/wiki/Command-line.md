# Command line 
ZT Studio has gained command line operations very early on.
This allows integrating this tool into automated workflows (scripts).

There are basically two types of arguments:
* **settings**: rather than relying on what has been configured (**settings.cfg**); enforce certain settings
* **actions**: makes ZT Studio run an action

Both `/name=value` and `/name:value` can be used. Names are not case sensitive.

While not all settings might make sense to be altered with the command line, they have been made possible.


# Actions
As for files and folders: they should be within the root path specified!

**Important:** you can only use 1 action per command line instruction. If combined with settings: all settings are processed before the action is performed.

Use like:
```
ZTStudio.exe /action.convertFile.toZT1="C:\Users\root\Documents\testcases\objects\aqbounce\idle\NE"
```

| Action                           | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| convertFile.toZT1                | Filename                 | Converts PNG file to ZT1 Graphic                                    |
| convertFile.toPNG                | Filename                 | Converts ZT1 Graphic to PNG                                         |
| convertFolder.toZT1              | Folder path              | Converts PNG files to ZT1 Graphics                                  |
| convertFolder.toPNG              | Folder path              | Converts ZT1 Graphics to PNG files                                  |
| offsetFix                        | Folder path              | Moves all graphics. Use with extra.offsetX and extra.offsetY.       |
| validate                         | File or folder path      | Checks ZT1 Graphics, color palettes and .ani files.                 |
| optimize                         | File or folder path      | Makes ZT1 Graphics smaller without changing how they look.          |
| shadowFormat                     | File or folder path      | Uses the Marine Mania shadow format for graphics which only         |
|                                  |                          | contain black.                                                      |
| compare                          | Filename                 | Compares a ZT1 Graphic with extra.compareWith.                      |
| buildZtd                         | Filename of the .ztd     | Creates a .ztd file from the root folder.                           |
| extractZtd                       | Filename of the .ztd     | Extracts to extra.destination, or to the root folder.               |
| selfTest                         |                          | Tests ZT Studio with temporary files.                               |
| listHashes *(experimental)*      | Folder path              | Creates file with list of hashes of each file in this folder.       |
|                                  |                          | Purpose: see if any changes in the source code of ZT Studio         |
|                                  |                          | cause any (unexpected) changes in the output (generated graphics)   |
| saveConfig                       | 1                        | Use if settings specified on the command line should be saved.      |

If no path is specified, the root folder is used.

An action never shows a window or a question. The result is written to the console and to **ZTStudio.log**. Scripts can use the exit code:

| Exit code | Explanation                                                                    |
| --------- | ------------------------------------------------------------------------------ |
| 0         | Success. For **compare**: both graphics look the same.                         |
| 1         | At least one file failed. For **compare**: the graphics are different.         |
| 2         | Invalid arguments, for example an unknown setting or a folder which does not exist. |
| 3         | Unexpected error. See the log.                                                 |

ZT Studio is a Windows program, so a command prompt does not wait for it. In a script:
```
start /wait "" "ZT Studio.exe" /action.validate /paths.root="C:\Users\root\Documents\zoo"
echo %ERRORLEVEL%
```



# Settings
The settings - with a few exceptions - are usually found in **settings.cfg**
If you see this in the settings.cfg file:

```
[conversionOptions]
pngFilesIndex=1
```

The command line translates to:
```
ZTStudio.exe /conversionOptions.pngFilesIndex=1
```

They are meant to be used in scripts. Mind: they are **NOT** saved by default, unless combined with **/action.saveConfig:1**

**conversionOptions**
Hint: might make more sense after reading [ZT1 Graphics Explained](ZT1-Graphics-Explained)

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| deleteOriginal                   | 0                        | Don't delete original files after conversion.                       |
|                                  | 1                        | Delete original files after conversion.                             |
| filenameDelimiter                | Character. Often _       | Defines the delimiter used in names. Optional, can be empty.        |
|                                  |                          | Used between the name of the ZT1 Graphic (e.g. NE) and              |
|                                  |                          | the PNG exported frame(s) (e.g. NE_0000.png, NE_0001.png,... )      |
| overwrite                        | 0                        | Do not overwrite destination file (if it exists).                   |
|                                  | 1                        | Do overwrite destination file (if it exists) without warning.       |
| pngFilesIndex                    | 0                        | Starts numbering of PNG files with 0 (when reading/writing).        |
|                                  | 1                        | Starts numbering of PNG files with 1 (when reading/writing).        |
| sharedPalette                    | 0                        | Always create a separate color palette per graphic.                 |
|                                  | 1                        | Try using a shared color palette between graphics.                  |

**editing**

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| animationSpeed                   | 1-1000                   | Default animation speed for new graphics.                           |
| individualRotationFix            | 0                        | All frames in the graphic are adjusted when changing offsets.       |
|                                  | 1                        | Only the offsets of the specified/displayed frame are altered.      |
| keepSharedPalette                | 0                        | Create a separate color palette when saving in the main window.     |
|                                  | 1                        | Keep using the shared color palette when saving in the main window. |
| autoReload                       | 0                        | Do not follow changes made by other programs.                       |
|                                  | 1                        | Reload the open graphic if another program changes it.              |


**exportOptions**

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| pngCrop                          | 0                        | Keep canvas size (512x512 pixels)                                   |
|                                  | 1                        | Crop to largest relevant width / height in this graphic.            |
|                                  | 2                        | Crop to relevant pixels of this frame.                              |
|                                  | 3                        | Crop around center (fast). Keeps the offsets.                       |
| pngRenderExtraframe              | 0                        | Render all frames, there is no background frame.                    |
|                                  | 1                        | Renders last frame of graphic as background for all other frames.   |
|                                  |                          | (example: all frames of smoke; last frame is building - Restaurant) |
| pngRenderExtraGraphic            | 0                        | Do not render a ZT1 Graphic as background.                          |
|                                  | 1                        | Renders a specified ZT1 Graphic as background.                      |
|                                  |                          | (example: the Rope Swing toy as background for swinging Orang Utan) |
| pngRenderTransparentBG           | 0                        | Renders ZT Studio's background color as PNG background color.       |
|                                  | 1                        | Renders PNG with a fully transparent background.                    |
| pngIndexed                       | 0                        | Creates 32 bit PNG files.                                           |
|                                  | 1                        | Creates PNG files which contain the color palette.                  |
| pngWriteInfo                     | 0                        | No extra information.                                               |
|                                  | 1                        | Creates a .nfo file with the speed, color palette and offsets.      |
|                                  |                          | This file is used again when converting to a ZT1 Graphic.           |
| ZT1AlwaysAddZTAFBytes            | 0                        | Skips the ZTAF-bytes when creating a ZT1 graphic.                   |
|                                  | 1                        | Enforces the use of ZTAF-bytes at the beginning of a graphic.       |
| ZT1Ani                           | 0                        | Do not create an .ani file.                                         |
|                                  | 1                        | Try to create an .ani file.                                         |


**paths**

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| root                             | <folder path>            | Specifies root project folder.                                      |
| pal8                             | <folder path>            | Folder with palettes of 8 replaceable colors. Default: pal8         |
| pal16                            | <folder path>            | Folder with palettes of 16 replaceable colors. Default: pal16       |

**palette**

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| importPNGForceAddColors          | 0                        | Identical colors are only added once when importing a palette.      |
|                                  | 1                        | Add all colors, even identical ones.                                |
| reservedColors                   | 0-24                     | Keeps the last colors of a new palette free, so they are not used   |
|                                  |                          | by accident. The game replaces 248-255 (8) and 232-247 (16).        |

**log**

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| level                            | 0-3                      | 0: nothing, 1: errors, 2: errors and information, 3: everything     |
| file                             | Filename                 | Other location for the log file. Never saved.                       |


**preview**

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| bgColor                          | VB.Net color value       | Specifies background color of canvas                                |
| fgColor                          | VB.Net color value       | Specifies foreground color (grid)                                   |
| footPrintX                       | 2, 4, 6, ...             | Sets the footprint of the X-axis. Jumps by 2. Limit: unknown.       |
| footPrintY                       | 2, 4, 6, ...             | Sets the footprint of the Y-axis. Jumps by 2. Limit: unknown.       |
| zoom                             | 25-800                   | Zoom of the preview in the main window, in %.                       |
| numPixels                        | 64-2048                  | Half of the size of the canvas. Default: 256                        |


**extra**
These settings are *NOT* exposed in ZT Studio, at the moment.
They allow to specify choices which are often shown to the user during processes.

| Setting                          | Value                    | Explanation                                                         |
| -------------------------------- | ------------------------ | ------------------------------------------------------------------- |
| colorQuantization                | 0                        | Don't apply color quantization.                                     |
|                                  | 1                        | Apply color quantization.                                           |
|                                  |                          | If a graphic contains more than 255 colors, prevent error message.  |
|                                  |                          | Instead, look for the best possible match within the palette.       | 
|                                  |                          | Expect color degradation!                                           |
| offsetX, offsetY                 | Number                   | For offsetFix. Positive: left/up. Negative: right/down.             |
| compareWith                      | Filename                 | For compare: the other ZT1 Graphic.                                 |
| destination                      | Folder path              | For extractZtd.                                                     |



