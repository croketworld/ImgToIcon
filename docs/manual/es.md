---
title: ImgToIcon
subtitle: Manual de usuario · versión 0.0.1
lang: es-ES
---

# Qué hace

ImgToIcon convierte imágenes a iconos `.ico`, a SVG con formas y a unos 50 formatos más. En Windows tiene ventana y consola; en Linux y macOS, consola. Las imágenes no salen de tu equipo.

# Instalar

Necesitas el [SDK de .NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) y [Git](https://git-scm.com/downloads). Abre una consola y escribe:

```
git clone https://github.com/croketworld/ImgToIcon.git
cd ImgToIcon
dotnet pack ImgToIcon --configuration Release --output paquete
dotnet tool install --global CroketWorld.ImgToIcon --add-source ./paquete
```

Para comprobarlo, escribe `imgtoicon --version`. Para abrir la ventana, en Windows:

```
dotnet run --project ImgToIconGUI --configuration Release
```

# Convertir con la ventana

![Ventana de ImgToIcon](../images/ventana-es.png)

1. Arrastra imágenes o carpetas a la ventana. Se crea una tarea con tu configuración.
2. Si quieres cambiarla, haz doble clic en ella.
3. Pulsa **Ejecutar en orden** para convertir las tareas de una en una, o **Ejecutar en paralelo** para hacer varias a la vez.
4. Mira el resultado en la columna **Progreso**. Si algo falla, ahí aparece el motivo.

| Botón | Qué hace |
| --- | --- |
| Nueva tarea… | Eliges las imágenes y los ajustes, y la añades a la cola. |
| Ejecutar ahora… | Igual, pero empieza sin esperar a las demás. |
| Quitar tarea | Quita las tareas seleccionadas que no están en curso. |
| Cancelar | Detiene la tarea seleccionada al acabar la imagen en la que está. |

También puedes usar el teclado en la lista: **Intro** abre la tarea y **Supr** la quita.

Al cerrar la ventana, termina la imagen que está en curso y no empieza nada más.

## Preparar una tarea

![Tarea nueva](../images/tarea-es.png)

1. Pulsa **Nueva tarea…** y añade las imágenes o una carpeta. Para quitar alguna, selecciónala y pulsa **Quitar seleccionadas** o la tecla **Supr**.
2. Elige el **Formato**. Solo se activan los ajustes que sirven para ese formato.
3. Si quieres otro tamaño, escribe el ancho y el alto. **Ajuste** decide si la imagen se ve entera, se recorta o se deforma.
4. Elige la carpeta de salida. Si la dejas vacía, cada resultado queda junto a su imagen.
5. Pulsa **Añadir a la cola**, o **Ejecutar ahora…** para empezar ya.

## Configuración

Abre el menú **ImgToIcon** y elige **Configuración**. Lo que elijas se usa en las tareas nuevas.

![Configuración](../images/configuracion-es.png)

- **General:** idioma, formato y carpeta de salida.
- **Comportamiento:** tamaños, ajuste, calidad, fondo, sufijo, SVG y cuántas tareas se hacen a la vez.
- **Visual:** tema claro, oscuro o el del dispositivo, letra y colores.

Se guarda en `%LOCALAPPDATA%\CroketWorld\ImgToIconGUI`. Si borras esa carpeta, vuelve la configuración inicial.

## Añadir un idioma

Copia `ImgToIconGUI-en.json`, de la carpeta `ImgToIconGUI/Resources/Translations`, junto al programa. Cámbiale el nombre, por ejemplo a `ImgToIconGUI-de.json`, y traduce los textos y el nombre del idioma. Aparecerá en Configuración al volver a abrir el programa. Los textos que falten salen en inglés.

# Convertir con la consola

![ImgToIcon en la consola](../images/consola-es.png)

| Quiero… | Escribo… |
| --- | --- |
| Un icono de Windows | `imgtoicon logo.png` |
| Un icono solo con algunos tamaños | `imgtoicon --sizes 16,32,256 logo.png` |
| Un SVG con formas | `imgtoicon --format svg logo.png` |
| Un PNG de 512 px a partir de un SVG | `imgtoicon --format png --size 512 logo.svg` |
| Una carpeta y sus subcarpetas a WebP | `imgtoicon --format webp --recursive --output-dir convertidas fotos` |
| Un JPEG con fondo blanco | `imgtoicon --format jpeg --background "#ffffff" logo.png` |
| Guardar un registro | `imgtoicon --log registro.txt logo.png` |
| Ver todas las opciones | `imgtoicon --help` |

Si escribes solo `imgtoicon`, se abre un menú con las mismas funciones.

# De imagen a SVG

![Imágenes originales y su SVG](../images/svg.png)

Los logotipos y los dibujos de colores planos quedan muy parecidos al original. Usa la imagen más grande que tengas. Una fotografía queda como un cartel de pocos colores y puede ocupar más. Para acercarte al original:

- sube los colores con `--colors 64`;
- o guarda los píxeles dentro del SVG con `--svg embed`. Se ve igual, pero no gana nitidez al ampliar.

# Dónde queda el resultado

- Junto a cada imagen, si no eliges carpeta. Si ahí no se puede escribir, en tu carpeta Imágenes y, si tampoco se puede, en la del programa.
- Si ya hay un archivo con ese nombre, el nuevo recibe un número. Con `--overwrite` lo reemplaza.
- La imagen original no se reemplaza nunca.

# Si algo no va bien

| Qué pasa | Qué puedes hacer |
| --- | --- |
| La consola no encuentra `imgtoicon` | Cierra la consola y abre otra. |
| «No es una imagen que se pueda leer» | Ábrela con otro programa para ver si está dañada. |
| «La ruta de salida coincide con la imagen original» | Elige otra carpeta o añade `--suffix -nuevo`. |
| Un GIF animado queda quieto | Usa GIF, WebP, APNG, AVIF, JXL o TIFF: los demás guardan una sola imagen. |
| En Linux no arranca | Instala el paquete `libgomp1`. |
| Es otra cosa | Escribe `imgtoicon --support` para abrir la página donde contarlo. |

# Desinstalar

```
dotnet tool uninstall --global CroketWorld.ImgToIcon
```
