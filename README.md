# ![FloralPatterns](./floral-patterns-white.svg)

FloralPatterns fills the black or white regions of an image with procedurally generated vines, leaves, buds, and flowers. Stems and leaves are green, and blossoms range from red, gold, and blue to apricot, violet, and pink. The output has a white background and follows the pixel dimensions and orientation of the displayed input image.

## Usage

The tool requires the .NET 10 SDK. It uses SkiaSharp to read and render images on Windows, macOS, and Linux. On Linux, install Fontconfig, available as `libfontconfig1` on Debian and Ubuntu.

```sh
dotnet run -- mask.png pattern.png
dotnet run -- mask.png pattern.svg --foreground white --preset 2 --count 160 --seed 42
```

Supported input formats include PNG, JPEG, BMP, and WebP. The output file extension determines whether the tool writes a raster PNG or an SVG with vector paths.

| Option | Description |
| --- | --- |
| `--foreground black\|white` | Selects the dark or light regions. The default is `black`. |
| `--threshold 0–255` | Brightness threshold. The tool treats values at or below it as dark. The default is `127`. Fully transparent pixels belong to neither region. |
| `--count 1–1000` | Requested number of Voronoi cells. Automatic density uses the selected fraction of the image to choose up to 200 cells, with at least one per connected region. Isolated single pixels are drawn as dots in automatic mode. |
| `--preset 1\|2\|3` | Leaf and flower style. `1` draws fan-shaped flowers, `2` draws rosettes, and `3` draws layered flowers with lobed leaves. The default is `1`. |
| `--seed INTEGER` | Random seed. The same input, options, and seed produce the same pattern. The default is `24301`. |
| `--help` | Shows command-line help. |

## Tests

The NUnit project exercises the CLI, image decoding and masking, geometry, layout, and PNG and SVG export.

```sh
dotnet test FloralPatterns.slnx
dotnet test FloralPatterns.slnx --collect "XPlat Code Coverage"
```

## How it works

The C# port follows Lingdong Huang's Dither sketch. Weighted best-candidate sampling places the Voronoi sites. The algorithm fits the cells to the image mask and uses Lloyd relaxation to even out their shared corners. [Original Dither sketch](https://github.com/LingDong-/dither-sketches/blob/main/ornalt.dh) · [MIT Media Lab project overview](https://www.media.mit.edu/projects/non-overlapping-floral-patterns/overview/)

`VoronoiMesh` builds the cells and their shared edges. `PatternLayout` traces vines along those edges, smooths them with Hobby splines, and places flowers, buds, and leaves. Unused cells receive individual petals. The renderer fits each motif and its outline inside the original mask before drawing. Vines are moved inward where possible and end with rounded caps where the mask interrupts them. `PatternExporter` writes the PNG or SVG file.
