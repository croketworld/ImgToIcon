# ImgToIcon

[Español (es-ES)](#español-es-es) · [English (en-GB)](#english-en-gb)

<p align="center">
  <img src="Assets/imgtoicon-logo.png" alt="ImgToIcon" width="160">
</p>

## Español (es-ES)

ImgToIcon convierte imágenes a iconos `.ico`, a SVG con formas y a unos 50 formatos más. Funciona desde la consola en Windows, Linux y macOS, y en Windows también tiene ventana. No envía nada a internet.

![Ventana de ImgToIcon](docs/images/ventana-es.png)

- **Iconos:** un `.ico` con 16, 24, 32, 48, 64, 128 y 256 px, o con los tamaños que elijas, y con transparencia.
- **De imagen a SVG:** dibuja la imagen con formas que se pueden ampliar sin perder nitidez.
- **De SVG a imagen:** dibuja el SVG al tamaño que pidas, también dentro de un icono.
- **Muchos archivos a la vez:** varias rutas, comodines, carpetas y subcarpetas.
- **No reemplaza nada sin permiso:** si el archivo ya existe, el nuevo recibe un número.
- **Español e inglés** en la consola y en la ventana.

### Descargar

En la página de [descargas](https://github.com/croketworld/ImgToIcon/releases/latest) hay un archivo para Windows y otro para Linux, los dos de 64 bits (x64). No se instalan y no necesitan .NET.

- **Windows:** extrae `ImgToIcon-<versión>-win-x64.zip` en una carpeta y abre una consola en ella. `ImgToIconGUI.exe` abre la ventana e `imgtoicon.exe` es la consola.
- **Linux:** extrae el archivo y ejecuta el programa:

```bash
tar -xzf ImgToIcon-*-linux-x64.tar.gz
cd ImgToIcon-*-linux-x64
./imgtoicon --version
```

En Linux solo hay consola. Algunas distribuciones necesitan además el paquete `libgomp1`.

En Linux hace falta la biblioteca `libicu`, que casi todas las distribuciones ya traen.

Los programas no llevan firma digital, así que Windows puede avisar de que no conoce al editor. Con `SHA256SUMS.txt` puedes comprobar que la descarga está completa.

### Compilar e instalar desde el código

Necesitas el [SDK de .NET 11](https://dotnet.microsoft.com/download/dotnet/11.0).

```console
git clone https://github.com/croketworld/ImgToIcon.git
cd ImgToIcon
```

Para tener la orden `imgtoicon` en cualquier carpeta:

```console
dotnet pack ImgToIcon --configuration Release --output paquete
dotnet tool install --global CroketWorld.ImgToIcon --add-source ./paquete
```

Para abrir la ventana, en Windows:

```console
dotnet run --project ImgToIconGUI --configuration Release
```

La guía completa está en PDF: [español](docs/ImgToIcon-manual-es.pdf) · [inglés](docs/ImgToIcon-manual-en.pdf).

### Usar la consola

![ImgToIcon en la consola](docs/images/consola-es.png)

```console
# Un icono de Windows
imgtoicon logo.png

# Un SVG con formas
imgtoicon --format svg logo.png

# Un PNG de 512 px a partir de un SVG
imgtoicon --format png --size 512 logo.svg

# Todas las imágenes de una carpeta y sus subcarpetas, a WebP
imgtoicon --format webp --quality 82 --recursive --output-dir convertidas fotos
```

Sin argumentos se abre un menú. En Windows también puedes soltar archivos o carpetas sobre el programa.

| Opción | Qué hace |
| --- | --- |
| `-f, --format <formato>` | Formato de salida. Si no lo indicas, `ico`. |
| `-o, --output-dir <carpeta>` | Carpeta de salida. Si no la indicas, junto a cada imagen. |
| `--size <N\|ANxAL>` | Cambia las dimensiones: `512` o `512x256`. |
| `--fit <contain\|cover\|stretch>` | Cómo se ajusta al nuevo tamaño: entera, recortada o deformada. |
| `--sizes <lista>` | Tamaños del icono, de 1 a 256: `16,32,256`. |
| `-q, --quality <1-100>` | Calidad de JPEG, WebP y AVIF. Si no la indicas, 90. |
| `--background <color>` | Color de los márgenes y del fondo: `#ffffff`. |
| `--svg <trace\|embed>` | SVG con formas, o con los píxeles originales dentro. |
| `--colors <2-256>` | Máximo de colores de un SVG con formas. Si no lo indicas, 24. |
| `--suffix <texto>` | Añade texto al nombre. |
| `--overwrite` | Reemplaza los archivos que ya existen. |
| `-r, --recursive` | Incluye las subcarpetas. |
| `--quiet`, `--silent` | Solo muestra los errores. |
| `--log <archivo>` | Añade a un archivo los resultados y los errores. |
| `--lang <es\|en>` | Idioma. Si no lo indicas, el del sistema. |
| `--formats`, `--help`, `--version`, `--menu`, `--support` | Formatos, ayuda, versión, menú y página para informar de un problema. |

La orden devuelve `0` si todo ha ido bien, `1` si ha fallado algún archivo y `2` si las opciones no son correctas.

### Qué esperar de un SVG

![Imágenes originales y su SVG](docs/images/svg.png)

Los logotipos, iconos y dibujos de colores planos quedan muy parecidos al original y ocupan poco. Parte del original más grande que tengas: uno de 32 px, como el de la izquierda, pierde detalle. **Una fotografía no queda igual:** queda como un cartel de pocos colores y puede ocupar más que la foto. Tienes tres opciones:

- subir los colores con `--colors 64`;
- reducir antes la imagen con `--size`;
- guardar los píxeles originales con `--svg embed`, que no gana nitidez al ampliar.

### Formatos y animaciones

`imgtoicon --formats` muestra los formatos que puede escribir. Las animaciones se conservan entre GIF, WebP, APNG, AVIF, JPEG XL y TIFF. En los demás se guarda el primer fotograma. De un archivo con capas o páginas se guarda la imagen más grande, salvo de TIFF a TIFF.

### Crear un ejecutable

Hay un perfil para cada sistema: `win64`, `win32`, `winarm64`, `lin64`, `linarm64`, `linmusl64`, `linmuslarm64` y `osxarm64`. El resultado es un solo archivo que no necesita .NET.

```console
dotnet publish ImgToIcon --configuration Release --property:PublishProfile=lin64
```

Se ha probado en Windows x64 y Ubuntu x64. Los demás perfiles se crean igual, pero no se han probado en su sistema.

### Desarrollo

```console
dotnet build ImgToIcon.slnx
dotnet test ImgToIcon.Tests
```

`ImgToIcon.Core` convierte las imágenes. `ImgToIcon` es la consola e `ImgToIconGUI`, la ventana. Las pruebas de `ImgToIconGUI.Tests` abren ventanas y solo funcionan en Windows. Las que usan el ratón, el navegador y la escala de verdad solo funcionan con `IMGTOICON_REAL=1`: úsalas en un Windows desechable. GitHub las pasa en cada cambio.

### Licencia

[MIT](LICENSE.txt). Usa [Magick.NET](https://github.com/dlemstra/Magick.NET), con licencia Apache 2.0. Los avisos de las librerías están en [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

---

## English (en-GB)

ImgToIcon converts images to `.ico` icons, to SVG with shapes and to about 50 other formats. It works from the console on Windows, Linux and macOS, and on Windows it also has a window. It sends nothing to the internet.

![ImgToIcon window](docs/images/window-en.png)

- **Icons:** an `.ico` with 16, 24, 32, 48, 64, 128 and 256 px, or with the sizes you choose, and with transparency.
- **From image to SVG:** draws the image with shapes that stay sharp when enlarged.
- **From SVG to image:** draws the SVG at the size you ask for, also inside an icon.
- **Many files at once:** several paths, wildcards, folders and subfolders.
- **Replaces nothing without permission:** if the file already exists, the new one gets a number.
- **Spanish and English** in the console and in the window.

### Download

The [downloads](https://github.com/croketworld/ImgToIcon/releases/latest) page has one file for Windows and one for Linux, both 64-bit (x64). There is nothing to install and they do not need .NET.

- **Windows:** extract `ImgToIcon-<version>-win-x64.zip` to a folder and open a console in it. `ImgToIconGUI.exe` opens the window and `imgtoicon.exe` is the console.
- **Linux:** extract the file and run the program:

```bash
tar -xzf ImgToIcon-*-linux-x64.tar.gz
cd ImgToIcon-*-linux-x64
./imgtoicon --version
```

Linux only has the console. Some distributions also need the `libgomp1` package.

On Linux you need the `libicu` library, which almost every distribution already has.

The programs are not digitally signed, so Windows may warn that it does not know the publisher. Use `SHA256SUMS.txt` to check that your download is complete.

### Build and install from the source code

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

```console
git clone https://github.com/croketworld/ImgToIcon.git
cd ImgToIcon
```

To have the `imgtoicon` command in any folder:

```console
dotnet pack ImgToIcon --configuration Release --output package
dotnet tool install --global CroketWorld.ImgToIcon --add-source ./package
```

To open the window, on Windows:

```console
dotnet run --project ImgToIconGUI --configuration Release
```

The full guide is a PDF: [English](docs/ImgToIcon-manual-en.pdf) · [Spanish](docs/ImgToIcon-manual-es.pdf).

### Use the console

![ImgToIcon in the console](docs/images/console-en.png)

```console
# A Windows icon
imgtoicon logo.png

# An SVG with shapes
imgtoicon --format svg logo.png

# A 512 px PNG from an SVG
imgtoicon --format png --size 512 logo.svg

# Every image in a folder and its subfolders, to WebP
imgtoicon --format webp --quality 82 --recursive --output-dir converted photos
```

Without arguments a menu opens. On Windows you can also drop files or folders on the program.

| Option | What it does |
| --- | --- |
| `-f, --format <format>` | Output format. Default: `ico`. |
| `-o, --output-dir <folder>` | Output folder. Default: next to each image. |
| `--size <N\|WxH>` | Changes the dimensions: `512` or `512x256`. |
| `--fit <contain\|cover\|stretch>` | How it fits the new size: whole, cropped or stretched. |
| `--sizes <list>` | Icon sizes, from 1 to 256: `16,32,256`. |
| `-q, --quality <1-100>` | Quality of JPEG, WebP and AVIF. Default: 90. |
| `--background <colour>` | Colour of the margins and the background: `#ffffff`. |
| `--svg <trace\|embed>` | SVG with shapes, or with the original pixels inside. |
| `--colors <2-256>` | Most colours in an SVG with shapes. Default: 24. |
| `--suffix <text>` | Adds text to the name. |
| `--overwrite` | Replaces existing files. |
| `-r, --recursive` | Includes subfolders. |
| `--quiet`, `--silent` | Only shows errors. |
| `--log <file>` | Adds the results and the errors to a file. |
| `--lang <es\|en>` | Language. Default: that of the system. |
| `--formats`, `--help`, `--version`, `--menu`, `--support` | Formats, help, version, menu and the page to report a problem. |

The command returns `0` if everything went well, `1` if a file failed and `2` if the options are wrong.

### What to expect from an SVG

![Original images and their SVG](docs/images/svg.png)

Logos, icons and drawings with flat colours look very close to the original and take little space. Start from the largest original you have: a 32 px one, like the one on the left, loses detail. **A photo does not look the same:** it looks like a poster with few colours and can take more space than the photo. You have three options:

- use more colours with `--colors 64`;
- make the image smaller first with `--size`;
- keep the original pixels with `--svg embed`, which does not get sharper when enlarged.

### Formats and animations

`imgtoicon --formats` shows the formats it can write. Animations are kept between GIF, WebP, APNG, AVIF, JPEG XL and TIFF. The other formats get the first frame. From a file with layers or pages it takes the largest image, except from TIFF to TIFF.

### Create an executable

There is a profile for each system: `win64`, `win32`, `winarm64`, `lin64`, `linarm64`, `linmusl64`, `linmuslarm64` and `osxarm64`. The result is a single file that does not need .NET.

```console
dotnet publish ImgToIcon --configuration Release --property:PublishProfile=lin64
```

It has been tested on Windows x64 and Ubuntu x64. The other profiles are created in the same way, but have not been tested on their systems.

### Development

```console
dotnet build ImgToIcon.slnx
dotnet test ImgToIcon.Tests
```

`ImgToIcon.Core` converts the images. `ImgToIcon` is the console and `ImgToIconGUI` is the window. The tests in `ImgToIconGUI.Tests` open windows and only work on Windows. Those that use the real mouse, browser and scale only work with `IMGTOICON_REAL=1`: use them in a Windows that you can throw away. GitHub runs them in every change.

### Licence

[MIT](LICENSE.txt). It uses [Magick.NET](https://github.com/dlemstra/Magick.NET), under the Apache 2.0 licence. The notices of the libraries are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).