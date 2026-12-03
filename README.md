# ImgToIcon — Conversor de imágenes e iconos / Image and icon converter

[Español (es-ES)](#español-es-es) · [English (en-GB)](#english-en-gb)

---

<p align="center">
  <img src="Assets/imgtoicon-logo.png" alt="Logotipo de ImgToIcon de CroketWorld" width="180">
</p>

## Español (es-ES)

**ImgToIcon** es una aplicación de consola multiplataforma de **CroketWorld** para convertir imágenes a iconos `.ico` y a otros formatos. Acepta varias imágenes en una misma ejecución, ofrece un menú interactivo y permite configurar cada conversión desde la línea de comandos.

### Características principales

- **Iconos ICO de varias resoluciones:** genera por defecto 16, 24, 32, 48, 64, 128 y 256 px, conservando la proporción y la transparencia.
- **Conversión por lotes:** admite cualquier número de rutas, carpetas, comodines y carpetas recursivas.
- **Menú de consola:** al iniciar sin argumentos puedes elegir el formato, la carpeta de salida y los ajustes de conversión.
- **Códecs disponibles al ejecutar:** `--formats` muestra los formatos de imagen que puede escribir la versión de Magick.NET incluida. Se incluyen formatos habituales como PNG, JPEG, WebP, BMP, GIF, TIFF y SVG, además de otros códecs disponibles en el paquete.
- **SVG:** acepta SVG como entrada. La salida SVG guarda el raster como PNG incrustado; no vectoriza los píxeles.
- **Salida segura:** si ya existe un archivo de destino, se crea otro con sufijo numérico. `--overwrite` permite reemplazarlo explícitamente.
- **Publicación autocontenida:** los perfiles de publicación generan un único ejecutable por sistema y arquitectura compatibles.

### Formatos

La lista exacta depende de los códecs incluidos en Magick.NET y se consulta con:

```console
imgtoicon --formats
```

La aplicación acepta imágenes raster admitidas por esos códecs y documentos SVG estáticos. Los archivos animados GIF/WebP conservan la animación si el códec de salida lo permite; ICO y SVG utilizan un único fotograma.

### Requisitos

- **Para compilar y empaquetar:** .NET SDK 11.
- **Para ejecutar una publicación autocontenida:** no hace falta instalar el runtime de .NET.
- **Linux:** algunas distribuciones requieren el runtime OpenMP `libgomp1` para cargar el códec nativo de Magick.NET.
- **Formatos y plataformas:** la publicación usa los códecs y RID incluidos en Magick.NET 15.1.1.

### Instalar como herramienta .NET

Una vez publicado el paquete en NuGet:

```console
dotnet tool install --global CroketWorld.ImgToIcon
imgtoicon --help
```

Para actualizar la herramienta:

```console
dotnet tool update --global CroketWorld.ImgToIcon
```

### Compilar y crear el paquete NuGet

```console
git clone https://github.com/croketworld/ImgToIcon.git
cd ImgToIcon
dotnet restore
dotnet build ImgToIcon.sln --configuration Release
dotnet pack ImgToIcon.csproj --configuration Release
```

El paquete de herramienta se genera bajo `bin/Release`. Para instalarlo desde una carpeta local:

```console
dotnet tool install --global CroketWorld.ImgToIcon --add-source ./bin/Release
```

### Uso desde la consola

```console
# Arrastrar archivos al ejecutable en Windows funciona igual que pasar varias rutas.
imgtoicon "foto uno.png" otra-foto.jpg

# Convertir a WebP con calidad 82 y guardar en una carpeta concreta.
imgtoicon --format webp --quality 82 --output-dir ./convertidas foto.png

# Crear un PNG cuadrado de 512 px.
imgtoicon --format png --size 512 logo.svg

# Convertir las imágenes de una carpeta y sus subcarpetas.
imgtoicon --recursive --output-dir ./iconos ./recursos

# Mostrar formatos y ayuda.
imgtoicon --formats
imgtoicon --help
```

Sin `--output-dir`, la aplicación intenta guardar junto a cada imagen. Si no tiene permisos, prueba la carpeta Imágenes del usuario y, después, la carpeta de la aplicación. Una carpeta indicada con `--output-dir` se usa tal cual; si no se puede escribir en ella, se muestra un error.

### Opciones principales

| Opción | Descripción |
| --- | --- |
| `-h, --help` | Muestra la ayuda. |
| `--formats` | Muestra los formatos de salida disponibles. |
| `--version` | Muestra la versión. |
| `--menu` | Abre el menú interactivo. |
| `-f, --format <formato>` | Formato de salida; consulta `--formats`. Por defecto: `ico`. |
| `-o, --out, --output-dir <carpeta>` | Carpeta de salida explícita. |
| `--sizes <lista>` | Tamaños ICO separados por comas, cada uno entre 1 y 256. |
| `--size <N\|ANxAL>` | Tamaño para formatos raster, por ejemplo `512` o `512x256`. |
| `--fit <contain\|cover\|stretch>` | Ajuste al cambiar el tamaño. Por defecto: `contain`. |
| `-q, --quality <1-100>` | Calidad para JPEG, WebP y AVIF. Por defecto: `90`. |
| `--background <hex>` | Color de relleno y fondo JPEG, por ejemplo `#ffffff`. |
| `--suffix <texto>` | Añade un sufijo al nombre del archivo. |
| `--overwrite` | Reemplaza una salida existente. |
| `--no-overwrite` | Conserva las salidas existentes (comportamiento predeterminado). |
| `-r, --recursive` | Busca imágenes en las subcarpetas. |
| `--quiet` | Oculta los mensajes de conversión correctos. |
| `--` | Trata el resto de argumentos como rutas, aunque empiecen por guion. |

### Perfiles de publicación

Cada perfil genera una publicación Release autocontenida de un solo archivo. Los destinos corresponden a los RID con binarios nativos incluidos por Magick.NET 15.1.1.

| Perfil | Runtime Identifier | Sistema / arquitectura |
| --- | --- | --- |
| `win64` | `win-x64` | Windows x64 |
| `win32` | `win-x86` | Windows x86 |
| `winarm64` | `win-arm64` | Windows ARM64 |
| `lin64` | `linux-x64` | Linux x64 (glibc) |
| `linarm64` | `linux-arm64` | Linux ARM64 (glibc) |
| `linmusl64` | `linux-musl-x64` | Linux x64 (musl/Alpine) |
| `linmuslarm64` | `linux-musl-arm64` | Linux ARM64 (musl/Alpine) |
| `osxarm64` | `osx-arm64` | macOS Apple Silicon |

En Visual Studio se puede seleccionar el perfil en **Publicar**. Desde la CLI:

```console
dotnet publish ImgToIcon.csproj --configuration Release --property:PublishProfile=win64
dotnet publish ImgToIcon.csproj --configuration Release --property:PublishProfile=lin64
```

Los demás perfiles usan el mismo comando, cambiando el nombre del perfil.

### Estructura del proyecto

```text
├── Assets/                 # Logotipo SVG, PNG e ICO
├── Properties/
│   └── PublishProfiles/    # Publicaciones de un solo archivo por RID
├── CommandLine.cs          # Parser de argumentos y opciones
├── ConsoleOutput.cs        # Salida de consola localizada
├── ImageConverter.cs       # Códecs, conversión y selección de salida
├── InteractiveMenu.cs      # Menú de consola
├── ImgToIcon.csproj        # Configuración .NET 11, NuGet y análisis
├── ImgToIcon.sln
├── LICENSE.txt
└── README.md
```

### Tecnología y licencia

- .NET 11
- Magick.NET 15.1.1 (ImageMagick)
- Licencia del proyecto: **MIT**

---

## English (en-GB)

**ImgToIcon** is a cross-platform **CroketWorld** console application for converting images to `.ico` icons and other formats. It accepts multiple images in one run, provides an interactive menu, and exposes conversion settings on the command line.

### Key features

- **Multi-resolution ICO files:** creates 16, 24, 32, 48, 64, 128 and 256 px images by default, preserving aspect ratio and transparency.
- **Batch conversion:** accepts any number of paths, folders, wildcards and recursive folder searches.
- **Console menu:** start without arguments to choose the format, output folder and conversion settings interactively.
- **Runtime codec discovery:** `--formats` lists image formats that the bundled Magick.NET version can write. Common formats include PNG, JPEG, WebP, BMP, GIF, TIFF and SVG, together with other codecs available in the package.
- **SVG:** accepts SVG input. SVG output embeds the raster as PNG; it does not trace pixels into vector paths.
- **Safe output:** an existing destination gets a numbered suffix. Use `--overwrite` to replace it explicitly.
- **Self-contained publishing:** publish profiles create a single executable for each supported system and architecture.

### Formats

The exact list depends on the codecs included with Magick.NET and can be displayed with:

```console
imgtoicon --formats
```

The application accepts raster images supported by those codecs and static SVG documents. Animated GIF/WebP files retain animation when the output codec supports it; ICO and SVG outputs use a single frame.

### Requirements

- **To build and pack:** .NET 11 SDK.
- **To run a self-contained publish:** a .NET runtime installation is not required.
- **Linux:** some distributions require the OpenMP runtime `libgomp1` to load Magick.NET's native codec.
- **Formats and platforms:** publishing uses the codecs and RIDs included in Magick.NET 15.1.1.

### Install as a .NET tool

After the package has been published to NuGet:

```console
dotnet tool install --global CroketWorld.ImgToIcon
imgtoicon --help
```

To update the tool:

```console
dotnet tool update --global CroketWorld.ImgToIcon
```

### Build and create the NuGet package

```console
git clone https://github.com/croketworld/ImgToIcon.git
cd ImgToIcon
dotnet restore
dotnet build ImgToIcon.sln --configuration Release
dotnet pack ImgToIcon.csproj --configuration Release
```

The tool package is created under `bin/Release`. To install it from a local folder:

```console
dotnet tool install --global CroketWorld.ImgToIcon --add-source ./bin/Release
```

### Command-line usage

```console
# Dragging files onto the executable in Windows is equivalent to passing multiple paths.
imgtoicon "photo one.png" another-photo.jpg

# Convert to WebP at quality 82 and use a specific output folder.
imgtoicon --format webp --quality 82 --output-dir ./converted photo.png

# Create a 512 px square PNG.
imgtoicon --format png --size 512 logo.svg

# Convert images in a folder and its subfolders.
imgtoicon --recursive --output-dir ./icons ./assets

# List formats and display help.
imgtoicon --formats
imgtoicon --help
```

Without `--output-dir`, the application first tries to save beside each image. If it cannot write there, it tries the user's Pictures folder and then the application folder. An explicit `--output-dir` is used as given; a write failure is reported.

### Main options

| Option | Description |
| --- | --- |
| `-h, --help` | Displays help. |
| `--formats` | Lists available output formats. |
| `--version` | Displays the version. |
| `--menu` | Opens the interactive menu. |
| `-f, --format <format>` | Output format; run `--formats` for the available list. Default: `ico`. |
| `-o, --out, --output-dir <folder>` | Explicit output folder. |
| `--sizes <list>` | Comma-separated ICO sizes, each between 1 and 256. |
| `--size <N\|WxH>` | Raster output size, such as `512` or `512x256`. |
| `--fit <contain\|cover\|stretch>` | How to fit a resized image. Default: `contain`. |
| `-q, --quality <1-100>` | JPEG, WebP and AVIF quality. Default: `90`. |
| `--background <hex>` | Padding and JPEG background colour, such as `#ffffff`. |
| `--suffix <text>` | Adds a suffix to the output filename. |
| `--overwrite` | Replaces an existing output file. |
| `--no-overwrite` | Keeps existing files (the default behaviour). |
| `-r, --recursive` | Searches input folders recursively. |
| `--quiet` | Hides successful conversion messages. |
| `--` | Treats remaining arguments as paths, even if they begin with a hyphen. |

### Publish profiles

Each profile produces a self-contained, single-file Release publish. These destinations match the RIDs with native binaries included by Magick.NET 15.1.1.

| Profile | Runtime Identifier | System / architecture |
| --- | --- | --- |
| `win64` | `win-x64` | Windows x64 |
| `win32` | `win-x86` | Windows x86 |
| `winarm64` | `win-arm64` | Windows ARM64 |
| `lin64` | `linux-x64` | Linux x64 (glibc) |
| `linarm64` | `linux-arm64` | Linux ARM64 (glibc) |
| `linmusl64` | `linux-musl-x64` | Linux x64 (musl/Alpine) |
| `linmuslarm64` | `linux-musl-arm64` | Linux ARM64 (musl/Alpine) |
| `osxarm64` | `osx-arm64` | macOS Apple Silicon |

In Visual Studio, select a profile under **Publish**. From the command line:

```console
dotnet publish ImgToIcon.csproj --configuration Release --property:PublishProfile=win64
dotnet publish ImgToIcon.csproj --configuration Release --property:PublishProfile=lin64
```

Use the same command with a different profile name for the other destinations.

### Project structure

```text
├── Assets/                 # SVG, PNG and ICO logo files
├── Properties/
│   └── PublishProfiles/    # Single-file publishes per RID
├── CommandLine.cs          # Argument parser and options
├── ConsoleOutput.cs        # Localized console output
├── ImageConverter.cs       # Codecs, conversion and output selection
├── InteractiveMenu.cs      # Console menu
├── ImgToIcon.csproj        # .NET 11, NuGet and analysis settings
├── ImgToIcon.sln
├── LICENSE.txt
└── README.md
```

### Technology and licence

- .NET 11
- Magick.NET 15.1.1 (ImageMagick)
- Project licence: **MIT**
