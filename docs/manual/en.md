---
title: ImgToIcon
subtitle: User manual · version 0.0.1
lang: en-GB
---

# What it does

ImgToIcon converts images to `.ico` icons, to SVG with shapes and to about 50 more formats. On Windows it has a window and a console; on Linux and macOS, a console. The images do not leave your computer.

# Install

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and [Git](https://git-scm.com/downloads). Open a console and type:

```
git clone https://github.com/croketworld/ImgToIcon.git
cd ImgToIcon
dotnet pack ImgToIcon --configuration Release --output package
dotnet tool install --global CroketWorld.ImgToIcon --add-source ./package
```

To check it, type `imgtoicon --version`. To open the window, on Windows:

```
dotnet run --project ImgToIconGUI --configuration Release
```

# Convert with the window

![ImgToIcon window](../images/window-en.png)

1. Drop images or folders on the window. A task is created with your settings.
2. To change it, double-click it.
3. Press **Run in order** to convert the tasks one by one, or **Run in parallel** to do several at the same time.
4. See the result in the **Progress** column. If something fails, the reason is there.

| Button | What it does |
| --- | --- |
| New task… | You choose the images and the settings, and add it to the queue. |
| Run now… | The same, but it starts without waiting for the others. |
| Remove task | Removes the selected tasks that are not running. |
| Cancel | Stops the selected task when the current image is finished. |

You can also use the keyboard in the list: **Enter** opens the task and **Delete** removes it.

When you close the window, the current image is finished and nothing else starts.

## Prepare a task

![New task](../images/task-en.png)

1. Press **New task…** and add the images or a folder. To remove one, select it and press **Remove selected** or the **Delete** key.
2. Choose the **Format**. Only the settings that work with that format are available.
3. If you want another size, type the width and the height. **Fit** decides whether the image is shown whole, cropped or stretched.
4. Choose the output folder. If you leave it empty, each result is saved next to its image.
5. Press **Add to queue**, or **Run now…** to start at once.

## Settings

Open the **ImgToIcon** menu and choose **Settings**. New tasks use what you choose here.

![Settings](../images/settings-en.png)

- **General:** language, format and output folder.
- **Behaviour:** sizes, fit, quality, background, suffix, SVG and how many tasks run at the same time.
- **Visual:** light or dark theme, or that of the device, font and colours.

They are saved in `%LOCALAPPDATA%\CroketWorld\ImgToIconGUI`. If you delete that folder, the initial settings come back.

## Add a language

Copy `ImgToIconGUI-en.json`, from the folder `ImgToIconGUI/Resources/Translations`, next to the program. Change its name, for example to `ImgToIconGUI-de.json`, and translate the texts and the name of the language. It appears in Settings when you open the program again. Missing texts are shown in English.

# Convert with the console

![ImgToIcon in the console](../images/console-en.png)

| I want… | I type… |
| --- | --- |
| A Windows icon | `imgtoicon logo.png` |
| An icon with only some sizes | `imgtoicon --sizes 16,32,256 logo.png` |
| An SVG with shapes | `imgtoicon --format svg logo.png` |
| A 512 px PNG from an SVG | `imgtoicon --format png --size 512 logo.svg` |
| A folder and its subfolders to WebP | `imgtoicon --format webp --recursive --output-dir converted photos` |
| A JPEG with a white background | `imgtoicon --format jpeg --background "#ffffff" logo.png` |
| To keep a log | `imgtoicon --log log.txt logo.png` |
| To see every option | `imgtoicon --help` |

If you only type `imgtoicon`, a menu with the same functions opens.

# From image to SVG

![Original images and their SVG](../images/svg.png)

Logos and drawings with flat colours look very similar to the original. Use the largest image you have. A photo looks like a poster with few colours and can be a larger file. To get closer to the original:

- use more colours with `--colors 64`;
- or keep the pixels inside the SVG with `--svg embed`. It looks the same, but it is not sharper when enlarged.

# Where the result is

- Next to each image, if you do not choose a folder. If it cannot be written there, in your Pictures folder and, failing that, in that of the program.
- If there is already a file with that name, the new one gets a number. `--overwrite` replaces it.
- The original image is never replaced.

# If something goes wrong

| What happens | What you can do |
| --- | --- |
| The console does not find `imgtoicon` | Close the console and open another one. |
| “It is not an image that can be read” | Open it with another program to see if it is damaged. |
| “The output path is the original image” | Choose another folder or add `--suffix -new`. |
| An animated GIF does not move | Use GIF, WebP, APNG, AVIF, JXL or TIFF: the others keep a single image. |
| It does not start on Linux | Install the `libgomp1` package. |
| Something else | Type `imgtoicon --support` to open the page to report it. |

# Uninstall

```
dotnet tool uninstall --global CroketWorld.ImgToIcon
```
