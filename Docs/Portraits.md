# Жители Пересечения

Исходный [атлас портретов](../Assets/GEX/Sokol/Resources/Citizens.png) создан встроенным ImageGen для GEX. Это 25 базовых рисунков для 512 действующих жителей. Несколько людей могут выглядеть похоже. Идентификатор, биография и все связи принадлежат конкретному жителю. При создании мира каждому назначается номер рисунка, который сохраняется вместе с ним.

В сетке 5 × 5 строки идут сверху вниз. Первые две показывают людей, дальше расположены эйраны, тархи и орумы. Для смешанных поселений учитывается вид самого жителя. Выбор правительства, работодателя или корабля не меняет облик. Размещение в интерфейсе задаёт [NavigationUI.Directory.cs](../Assets/GEX/Sokol/Runtime/NavigationUI.Directory.cs). При замене атласа сохраняй порядок ячеек и файл `.meta`, чтобы прежние жители не поменялись местами.

## Запрос для ImageGen

```text
Use case: stylized-concept
Asset type: a SINGLE square video game portrait texture atlas. Original people who live among orbital cities in two merging galaxies, for the universe of GEX.
Composition: a rigid regular grid of exactly FIVE columns and FIVE rows of individual SQUARE head and shoulder portraits, 25 tiles total. Fill the image edge to edge, each exactly 20% of the width and height, no gutters, strips, borders, frames or margins. Each bust belongs in its own tile. All heads centered, entirely inside their squares with a little headroom, face fills most of the square and looks at the viewer with nuanced real personality. Each tile has a moody, plain, desaturated midnight blue background and a gentle cool rim light. No text or symbols anywhere.
Style: very high quality hand-painted realistic sci-fi game concept art with clean chunky sculpted brushwork in the shadows, crisp silhouettes, textured utilitarian civilian pressure suit collars and warm face light. Natural believable details, age and history, strong shapes readable at 100 pixels. Rich but restrained silver, copper, ice blue and amber, individually varied workwear.
Row 1 ONLY five original male human adults, distinct ethnicities and hairstyles from left to right ages 21, 28, 36, 48, 62.
Row 2 ONLY five original female human adults, distinct ethnicities and hairstyles from left to right ages 20, 29, 37, 49, 62.
Row 3 ONLY five different Eiran gas planet natives. Luminous, very graceful aquatic nonhuman translucent blue teal skin, elegant glassy sweeping fins and small lateral fronds for sensing electric fields, large expressive dark eyes, no hair.
Row 4 ONLY five different Tarkh individuals. Alien six-limbed desert species with two nerve centers, broad symmetrical paired crowns of angular jade, olive and ocher mineral chitin, four intelligent copper eyes in two pairs, layered mandible plates and a rugged neck. No human noses.
Row 5 ONLY five different Orum individuals. Each is a colony of thousands of glowing ember-bright amber tiny organisms held in a dark translucent ceramic lattice shell shaped like a slightly asymmetric faceted helmet, with abstract glowing constellations where eyes would be. Very unusual, no human faces at all here.
Constraints: 5 by 5 grid of equal size square portraits ONLY. Identical scale throughout. Never merge portraits. All characters are original fictional adults in clothing. No logos, words, letters, digits, UI, nameplates, weapons, recognizable characters or franchise designs.
```
