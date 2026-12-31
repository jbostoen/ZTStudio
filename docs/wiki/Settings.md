# Settings

Settings are all managed in ZT Studio's Settings window, although they can sometimes be altered in other places in the user interface as well.
In the most recent versions of ZT Studio, settings are explained much more in-depth in ZT Studio when hovering over a label.

![Settings window (6th of September, 2019](screenshots/ZTStudio_settings_20190906.png)


New settings:
* **Keep using a shared color palette when saving a graphic in the main window**: off by default. A graphic which uses the palette of its folder then no longer gets its own palette.
* **Reload the graphic in the main window if another program changes it**
* **Keep the color palette in the PNG files (indexed PNG)**
* **Save the speed, color palette and position of each frame in a .nfo file**: this file is used again when converting to a ZT1 Graphic, also when the PNG files are cropped.
* **Number of replaceable colors to reserve at the end of the palette**
* **Log file**: how much is written to **ZTStudio.log**. This file is in the folder of ZT Studio, or in %LOCALAPPDATA%\ZTStudio if that folder is read-only.

They are stored in **settings.cfg**.
The INI file is indirectly explained by [Command line](Command-line)