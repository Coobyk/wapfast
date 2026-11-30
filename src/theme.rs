//! Renderer-independent colour palettes.
//!
//! Colours are plain sRGB triplets. Host interfaces decide how to draw with
//! them; this module only provides WapFast's built-in palettes, custom
//! palette-file parsing, colour derivation, and small colour calculations.

use std::collections::{BTreeMap, BTreeSet};

use serde::{Deserialize, Serialize};

/// A plain sRGB colour.
pub type Rgb = [u8; 3];

const WHITE: Rgb = [255, 255, 255];
const LIGHT_SHADOW_ALPHA: u8 = 50;

/// Messages' grey for others' balloons in the light appearance.
pub const MESSAGES_GRAY_LIGHT: Rgb = [0xe9, 0xe9, 0xeb];
/// Messages' grey for others' balloons in the dark appearance.
pub const MESSAGES_GRAY_DARK: Rgb = [0x3b, 0x3b, 0x3d];
/// iMessage blue, top and bottom, in the light appearance.
pub const MESSAGES_BLUE_LIGHT: [Rgb; 2] = [[0x5a, 0xc8, 0xfa], [0x00, 0x88, 0xff]];
/// iMessage blue, top and bottom, in the dark appearance.
pub const MESSAGES_BLUE_DARK: [Rgb; 2] = [[0x40, 0x9c, 0xff], [0x00, 0x91, 0xff]];

/// The colour names every palette file may set.
pub const COLOR_NAMES: [&str; 21] = [
    "window",
    "panel",
    "surface",
    "surface_hover",
    "surface_active",
    "outline",
    "text",
    "secondary",
    "dim",
    "accent",
    "accent_hover",
    "on_accent",
    "danger",
    "warning",
    "overlay",
    "shadow",
    "chat",
    "bubble_in",
    "bubble_out",
    "link",
    "read",
];

/// The shape of message bubbles.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "lowercase")]
pub enum BubbleStyle {
    /// Softly rounded, lifted by a shadow, with a tail at the top of a run.
    #[default]
    WhatsApp,
    /// Rounder, flat bubbles as macOS Messages draws them.
    Messages,
}

/// WapFast's conversation and interface colours.
#[derive(Clone, Copy, Debug, PartialEq, Serialize, Deserialize)]
pub struct Palette {
    pub dark: bool,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub window: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub panel: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub surface: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub surface_hover: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub surface_active: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub outline: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub text: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub secondary: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub dim: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub accent: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub accent_hover: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub on_accent: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub danger: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub warning: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub overlay: Rgb,
    /// Shadow colour. Opacity is a host rendering decision; the built-in
    /// light-theme opacity is [`LIGHT_SHADOW_OPACITY`].
    #[serde(deserialize_with = "deserialize_rgb")]
    pub shadow: Rgb,
    /// Conversation background behind message bubbles.
    #[serde(deserialize_with = "deserialize_rgb")]
    pub chat: Rgb,
    /// Incoming message bubble.
    #[serde(deserialize_with = "deserialize_rgb")]
    pub bubble_in: Rgb,
    /// Outgoing message bubble.
    #[serde(deserialize_with = "deserialize_rgb")]
    pub bubble_out: Rgb,
    #[serde(deserialize_with = "deserialize_rgb")]
    pub link: Rgb,
    /// Read-receipt blue.
    #[serde(deserialize_with = "deserialize_rgb")]
    pub read: Rgb,
    /// How message bubbles are shaped. Neither palette files nor cached
    /// custom themes can set it.
    #[serde(skip, default)]
    pub bubbles: BubbleStyle,
}

/// Opacity hosts should use for [`Palette::shadow`] when drawing the light
/// theme's small shadows.
pub const LIGHT_SHADOW_OPACITY: u8 = LIGHT_SHADOW_ALPHA;
/// Opacity hosts should use for dark-theme shadows.
pub const DARK_SHADOW_OPACITY: u8 = 140;

impl Palette {
    pub fn dark() -> Self {
        Self {
            dark: true,
            window: rgb(0x0b141a),
            panel: rgb(0x111b21),
            surface: rgb(0x202c33),
            surface_hover: rgb(0x2a3942),
            surface_active: rgb(0x35444d),
            outline: rgb(0x222d34),
            text: rgb(0xe9edef),
            secondary: rgb(0x97a5ae),
            dim: rgb(0x8a989f),
            accent: rgb(0x00a884),
            accent_hover: rgb(0x06cf9c),
            on_accent: rgb(0x0b141a),
            danger: rgb(0xf15c6d),
            warning: rgb(0xffd279),
            overlay: rgb(0x233138),
            shadow: [0, 0, 0],
            chat: rgb(0x0b141a),
            bubble_in: rgb(0x202c33),
            bubble_out: rgb(0x005c4b),
            link: rgb(0x53bdeb),
            read: rgb(0x53bdeb),
            bubbles: BubbleStyle::WhatsApp,
        }
    }

    /// A dark theme in the neutral greys and iMessage blue of macOS Messages.
    pub fn messages() -> Self {
        Self {
            dark: true,
            window: rgb(0x1e1e1e),
            panel: rgb(0x262627),
            surface: rgb(0x323234),
            surface_hover: rgb(0x3a3a3c),
            surface_active: rgb(0x464649),
            outline: rgb(0x38383a),
            text: rgb(0xf5f5f7),
            secondary: rgb(0xaeaeb2),
            dim: rgb(0xa4a4a9),
            accent: rgb(0x0091ff),
            accent_hover: rgb(0x409cff),
            on_accent: WHITE,
            danger: rgb(0xff453a),
            warning: rgb(0xffd60a),
            overlay: rgb(0x2c2c2e),
            shadow: [0, 0, 0],
            chat: rgb(0x1e1e1e),
            bubble_in: MESSAGES_GRAY_DARK,
            bubble_out: MESSAGES_BLUE_DARK[0],
            link: rgb(0x64d2ff),
            read: rgb(0x64d2ff),
            bubbles: BubbleStyle::Messages,
        }
    }

    /// The Messages theme in macOS's light greys.
    pub fn messages_light() -> Self {
        Self {
            dark: false,
            window: WHITE,
            panel: rgb(0xf2f2f4),
            surface: rgb(0xe8e8ea),
            surface_hover: rgb(0xdedee0),
            surface_active: rgb(0xd1d1d6),
            outline: rgb(0xd8d8dc),
            text: rgb(0x1d1d1f),
            secondary: rgb(0x5e5e63),
            dim: rgb(0x646469),
            accent: rgb(0x0088ff),
            accent_hover: rgb(0x0068da),
            on_accent: WHITE,
            danger: rgb(0xd70015),
            warning: rgb(0xa05a00),
            overlay: WHITE,
            shadow: [0, 0, 0],
            chat: WHITE,
            bubble_in: MESSAGES_GRAY_LIGHT,
            bubble_out: MESSAGES_BLUE_LIGHT[0],
            link: rgb(0x0066cc),
            read: rgb(0x0066cc),
            bubbles: BubbleStyle::Messages,
        }
    }

    pub fn light() -> Self {
        Self {
            dark: false,
            window: rgb(0xf0f2f5),
            panel: WHITE,
            surface: rgb(0xf0f2f5),
            surface_hover: rgb(0xe6e9ec),
            surface_active: rgb(0xd9dde1),
            outline: rgb(0xe9edef),
            text: rgb(0x111b21),
            secondary: rgb(0x515f67),
            dim: rgb(0x636b72),
            accent: rgb(0x008069),
            accent_hover: rgb(0x006e5a),
            on_accent: WHITE,
            danger: rgb(0xea0038),
            warning: rgb(0xa06b00),
            overlay: WHITE,
            shadow: [0, 0, 0],
            chat: rgb(0xefeae2),
            bubble_in: WHITE,
            bubble_out: rgb(0xd9fdd3),
            link: rgb(0x027eb5),
            read: rgb(0x027eb5),
            bubbles: BubbleStyle::WhatsApp,
        }
    }

    /// The palette for a dark (`true`) or light system appearance.
    pub fn for_dark(dark: bool) -> Self {
        if dark { Self::dark() } else { Self::light() }
    }

    /// The two ends of the gradient your own bubbles run through in the
    /// Messages style, top of the view to bottom. `None` elsewhere.
    pub fn bubble_out_gradient(&self) -> Option<(Rgb, Rgb)> {
        (self.bubbles == BubbleStyle::Messages).then(|| {
            let [_, bottom] = if self.dark {
                MESSAGES_BLUE_DARK
            } else {
                MESSAGES_BLUE_LIGHT
            };
            (self.bubble_out, bottom)
        })
    }

    /// Whether this is the Messages theme's glassy visual style.
    pub fn vibrant(&self) -> bool {
        self.bubbles == BubbleStyle::Messages
    }

    /// The chat list's background.
    pub fn sidebar(&self) -> Rgb {
        self.panel
    }

    /// The navigation rail's background: the chat list's, one shade darker.
    pub fn rail(&self) -> Rgb {
        let shade = if self.dark { 0.22 } else { 0.05 };
        scale(self.sidebar(), 1.0 - shade)
    }

    /// The palette for a message bubble's contents. Secondary and dim text,
    /// and the read ticks, move toward the text colour far enough to stay
    /// readable on the bubble.
    pub fn on_bubble(&self, own: bool) -> Self {
        let fill = if own { self.bubble_out } else { self.bubble_in };
        let own_messages = own && self.bubbles == BubbleStyle::Messages;
        if own_messages {
            return Self {
                text: WHITE,
                secondary: readable_on(fill, mix(fill, WHITE, 0.2), WHITE, 4.5),
                dim: readable_on(fill, mix(fill, WHITE, 0.2), WHITE, 4.5),
                link: WHITE,
                read: WHITE,
                window: mix(fill, [0, 0, 0], 0.55),
                accent: WHITE,
                accent_hover: WHITE,
                on_accent: fill,
                ..*self
            };
        }
        Self {
            secondary: readable_on(fill, self.secondary, self.text, 4.5),
            dim: readable_on(fill, self.dim, self.text, 4.5),
            read: readable_on(fill, self.read, self.text, 3.0),
            ..*self
        }
    }

    /// Group-sender color derived from the avatar hue.
    pub fn sender(&self, hue: f32) -> Rgb {
        if self.dark {
            hsl_rgb(hue, 0.6, 0.68)
        } else {
            hsl_rgb(hue, 0.65, 0.38)
        }
    }

    /// Avatar background derived from the chat hue.
    pub fn avatar(&self, hue: f32) -> Rgb {
        let (saturation, lightness) = if self.dark {
            (0.38, 0.42)
        } else {
            (0.45, 0.62)
        };
        hsl_rgb(hue, saturation, lightness)
    }

    /// Sets the colour called `name`. Returns `false` for a name this
    /// palette does not have.
    pub fn set(&mut self, name: &str, color: Rgb) -> bool {
        match name {
            "window" => self.window = color,
            "panel" => self.panel = color,
            "surface" => self.surface = color,
            "surface_hover" => self.surface_hover = color,
            "surface_active" => self.surface_active = color,
            "outline" => self.outline = color,
            "text" => self.text = color,
            "secondary" => self.secondary = color,
            "dim" => self.dim = color,
            "accent" => self.accent = color,
            "accent_hover" => self.accent_hover = color,
            "on_accent" => self.on_accent = color,
            "danger" => self.danger = color,
            "warning" => self.warning = color,
            "overlay" => self.overlay = color,
            "shadow" => self.shadow = color,
            "chat" => self.chat = color,
            "bubble_in" => self.bubble_in = color,
            "bubble_out" => self.bubble_out = color,
            "link" => self.link = color,
            "read" => self.read = color,
            _ => return false,
        }
        true
    }

    /// Fills chat colours a palette file left out from the interface colours
    /// it did set, while keeping explicit chat colours.
    pub fn derive(&mut self, given: &BTreeSet<&str>) {
        if given.contains("window") && !given.contains("chat") {
            self.chat = self.window;
        }
        if given.contains("surface") && !given.contains("bubble_in") {
            self.bubble_in = mix(self.surface, self.text, 0.05);
        }
        if given.contains("accent") {
            if !given.contains("bubble_out") {
                self.bubble_out = mix(self.surface, self.accent, 0.24);
            }
            if !given.contains("link") {
                self.link = self.accent;
            }
            if !given.contains("read") {
                self.read = self.accent;
            }
        }
        if given.contains("panel") && !given.contains("overlay") {
            self.overlay = self.panel;
        }
    }
}

const fn rgb(value: u32) -> Rgb {
    [
        ((value >> 16) & 0xff) as u8,
        ((value >> 8) & 0xff) as u8,
        (value & 0xff) as u8,
    ]
}

/// Formats a colour as lowercase `#rrggbb`.
pub fn hex(color: Rgb) -> String {
    format!("#{:02x}{:02x}{:02x}", color[0], color[1], color[2])
}

/// Reads `#RRGGBB`. For compatibility with older palette files, `#RRGGBBAA`
/// is accepted and its alpha is ignored.
pub fn parse_color(value: &str) -> Option<Rgb> {
    let hex = value.strip_prefix('#')?;
    if !matches!(hex.len(), 6 | 8) || !hex.bytes().all(|c| c.is_ascii_hexdigit()) {
        return None;
    }
    let value = u32::from_str_radix(hex, 16).ok()?;
    let [a, b, c, d] = value.to_be_bytes();
    Some(if hex.len() == 6 { [b, c, d] } else { [a, b, c] })
}

/// Linear interpolation between two colours. `amount` is how much of `to`
/// is present.
pub fn mix(from: Rgb, to: Rgb, amount: f32) -> Rgb {
    let amount = amount.clamp(0.0, 1.0);
    std::array::from_fn(|channel| {
        (f32::from(from[channel]) * (1.0 - amount) + f32::from(to[channel]) * amount).round() as u8
    })
}

/// Multiplies each channel by `factor`.
pub fn scale(color: Rgb, factor: f32) -> Rgb {
    std::array::from_fn(|channel| {
        (f32::from(color[channel]) * factor)
            .round()
            .clamp(0.0, 255.0) as u8
    })
}

/// Converts HSL to RGB. `hue` is in degrees.
pub fn hsl_rgb(hue: f32, saturation: f32, lightness: f32) -> Rgb {
    let chroma = (1.0 - (2.0 * lightness - 1.0).abs()) * saturation;
    let sector = hue.rem_euclid(360.0) / 60.0;
    let x = chroma * (1.0 - (sector % 2.0 - 1.0).abs());
    let (r, g, b) = match sector as u32 {
        0 => (chroma, x, 0.0),
        1 => (x, chroma, 0.0),
        2 => (0.0, chroma, x),
        3 => (0.0, x, chroma),
        4 => (x, 0.0, chroma),
        _ => (chroma, 0.0, x),
    };
    let m = lightness - chroma / 2.0;
    let channel = |value: f32| ((value + m) * 255.0).round().clamp(0.0, 255.0) as u8;
    [channel(r), channel(g), channel(b)]
}

/// WCAG relative luminance of an opaque sRGB colour.
pub fn relative_luminance(color: Rgb) -> f32 {
    let linear = |value: u8| {
        let value = f32::from(value) / 255.0;
        if value <= 0.04045 {
            value / 12.92
        } else {
            ((value + 0.055) / 1.055).powf(2.4)
        }
    };
    0.2126 * linear(color[0]) + 0.7152 * linear(color[1]) + 0.0722 * linear(color[2])
}

/// WCAG contrast ratio between two opaque colours.
pub fn contrast(a: Rgb, b: Rgb) -> f32 {
    let (light, dark) = {
        let (a, b) = (relative_luminance(a), relative_luminance(b));
        (a.max(b), a.min(b))
    };
    (light + 0.05) / (dark + 0.05)
}

/// Moves `color` toward `target` until it reaches `ratio` on `background`,
/// or close enough after a fixed number of bisection steps.
fn readable_on(background: Rgb, color: Rgb, target: Rgb, ratio: f32) -> Rgb {
    if contrast(color, background) >= ratio {
        return color;
    }
    let mut low = 0.0f32;
    let mut high = 1.0f32;
    let mut best = target;
    for _ in 0..24 {
        let middle = (low + high) / 2.0;
        let candidate = mix(color, target, middle);
        if contrast(candidate, background) >= ratio {
            best = candidate;
            high = middle;
        } else {
            low = middle;
        }
    }
    best
}

/// The base a custom palette starts from.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash, Deserialize)]
#[serde(rename_all = "lowercase")]
pub enum Base {
    #[default]
    Dark,
    Light,
}

impl Base {
    pub fn palette(self) -> Palette {
        match self {
            Self::Dark => Palette::dark(),
            Self::Light => Palette::light(),
        }
    }
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct PaletteFile {
    #[serde(default)]
    base: Base,
    #[serde(default)]
    colors: BTreeMap<String, String>,
}

/// Reads a palette file: its base, then each colour it sets.
///
/// Fails on invalid JSON, an unknown field, a malformed colour, or a colour
/// name the palette does not have. The error names the colour.
pub fn parse_palette(text: &str) -> Result<Palette, String> {
    let file: PaletteFile = serde_json::from_str(text).map_err(|error| error.to_string())?;
    let mut palette = file.base.palette();
    for (name, value) in &file.colors {
        let color =
            parse_color(value).ok_or_else(|| format!("{name}: expected #RRGGBB or #RRGGBBAA"))?;
        if !palette.set(name, color) {
            return Err(format!("unknown color: {name}"));
        }
    }
    let given: BTreeSet<&str> = file.colors.keys().map(String::as_str).collect();
    palette.derive(&given);
    Ok(palette)
}

/// One of WapFast's built-in palettes.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum Preset {
    Dark,
    Light,
    MessagesDark,
    MessagesLight,
}

impl Preset {
    pub const ALL: [Preset; 4] = [
        Self::Dark,
        Self::Light,
        Self::MessagesDark,
        Self::MessagesLight,
    ];

    pub fn name(self) -> &'static str {
        match self {
            Self::Dark => "WapFast Dark",
            Self::Light => "WapFast Light",
            Self::MessagesDark => "Messages Dark",
            Self::MessagesLight => "Messages Light",
        }
    }

    pub fn filename(self) -> &'static str {
        match self {
            Self::Dark => "WapFast Dark.json",
            Self::Light => "WapFast Light.json",
            Self::MessagesDark => "Messages Dark.json",
            Self::MessagesLight => "Messages Light.json",
        }
    }

    pub fn palette(self) -> Palette {
        match self {
            Self::Dark => Palette::dark(),
            Self::Light => Palette::light(),
            Self::MessagesDark => Palette::messages(),
            Self::MessagesLight => Palette::messages_light(),
        }
    }
}

/// A palette, known by its filename or built-in preset name.
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
pub struct CustomTheme {
    pub filename: String,
    pub palette: Palette,
}

impl CustomTheme {
    pub fn preset(preset: Preset) -> Self {
        Self {
            filename: preset.filename().to_owned(),
            palette: preset.palette(),
        }
    }

    /// The name shown for the theme's filename.
    pub fn display_name(&self) -> &str {
        display_name(&self.filename)
    }
}

/// Every built-in palette.
pub fn presets() -> impl Iterator<Item = CustomTheme> {
    Preset::ALL.into_iter().map(CustomTheme::preset)
}

/// The name a theme's filename is shown under: the filename without its
/// `.json`, or the whole filename when it has none.
pub fn display_name(filename: &str) -> &str {
    let stem = filename.len().checked_sub(".json".len()).and_then(|at| {
        filename
            .get(at..)
            .filter(|extension| extension.eq_ignore_ascii_case(".json"))
            .and_then(|_| filename.get(..at))
    });
    stem.filter(|stem| !stem.is_empty()).unwrap_or(filename)
}

/// Reads a cached theme from settings, treating a damaged one as absent so
/// the rest of the settings still load.
///
/// For `#[serde(default, deserialize_with = "read_cached_theme")]` on an
/// `Option<CustomTheme>` field.
pub fn read_cached_theme<'de, D>(deserializer: D) -> Result<Option<CustomTheme>, D::Error>
where
    D: serde::Deserializer<'de>,
{
    let value = serde_json::Value::deserialize(deserializer)?;
    if value.is_null() {
        return Ok(None);
    }
    match serde_json::from_value(value) {
        Ok(theme) => Ok(Some(theme)),
        Err(error) => {
            log::warn!("ignoring an unreadable cached theme: {error}");
            Ok(None)
        }
    }
}

/// Accepts the current `[r,g,b]` form, the old `[r,g,b,a]` cache form,
/// and a hex string.
fn deserialize_rgb<'de, D>(deserializer: D) -> Result<Rgb, D::Error>
where
    D: serde::Deserializer<'de>,
{
    use serde::de::Error as _;

    let value = serde_json::Value::deserialize(deserializer)?;
    match value {
        serde_json::Value::Array(values) if values.len() == 3 || values.len() == 4 => {
            let mut rgb = [0; 3];
            for (index, channel) in rgb.iter_mut().enumerate() {
                *channel = values[index]
                    .as_u64()
                    .and_then(|value| u8::try_from(value).ok())
                    .ok_or_else(|| D::Error::custom("expected colour channels from 0 to 255"))?;
            }
            Ok(rgb)
        }
        serde_json::Value::String(text) => {
            parse_color(&text).ok_or_else(|| D::Error::custom("expected #RRGGBB or #RRGGBBAA"))
        }
        _ => Err(D::Error::custom("expected an RGB array or hex colour")),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn built_in_palettes_have_readable_text_on_bubbles() {
        for preset in Preset::ALL {
            let palette = preset.palette();
            for own in [false, true] {
                let fill = if own {
                    palette.bubble_out
                } else {
                    palette.bubble_in
                };
                let bubble = palette.on_bubble(own);
                let target = 4.5_f32.min(contrast(bubble.text, fill) - 0.01);
                assert!(
                    contrast(bubble.secondary, fill) >= target,
                    "{}: secondary text is unreadable",
                    preset.name()
                );
            }
        }
    }

    #[test]
    fn presets_are_named_and_distinct() {
        let themes: Vec<_> = presets().collect();
        assert_eq!(themes.len(), Preset::ALL.len());
        assert_eq!(themes[0].display_name(), "WapFast Dark");
        assert!(
            themes
                .windows(2)
                .all(|pair| pair[0].palette != pair[1].palette)
        );
    }

    #[test]
    fn palette_files_set_every_colour_and_keep_explicit_chat_colours() {
        let palette = parse_palette(
            r##"{"base":"light","colors":{"window":"#101010","accent":"#203040","chat":"#010203","bubble_out":"#040506","shadow":"#00000080"}}"##,
        )
        .unwrap();
        assert!(!palette.dark);
        assert_eq!(palette.chat, [1, 2, 3]);
        assert_eq!(palette.bubble_out, [4, 5, 6]);
        assert_eq!(palette.link, [32, 48, 64]);
        assert_eq!(palette.panel, Palette::light().panel);
        assert!(parse_palette(r##"{"colors":{"typo":"#ffffff"}}"##).is_err());
    }

    #[test]
    fn derived_chat_colours_follow_their_base_colours() {
        let palette = parse_palette(
            r##"{"colors":{"window":"#101010","surface":"#202020","accent":"#304050","panel":"#303030"}}"##,
        )
        .unwrap();
        assert_eq!(palette.chat, palette.window);
        assert_eq!(palette.link, palette.accent);
        assert_eq!(palette.read, palette.accent);
        assert_eq!(palette.overlay, palette.panel);
        assert_ne!(palette.bubble_in, palette.bubble_out);
    }

    #[test]
    fn rgb_deserialization_accepts_old_four_channel_caches_and_hex() {
        let palette: Palette = serde_json::from_str(&format!(
            r#"{{"dark":true,{}}}"#,
            COLOR_NAMES
                .iter()
                .enumerate()
                .map(|(index, name)| {
                    if index == 0 {
                        format!("\"{name}\":[1,2,3,255]")
                    } else if index == 1 {
                        "\"panel\":\"#102030\"".to_owned()
                    } else {
                        format!("\"{name}\":[1,2,3]")
                    }
                })
                .collect::<Vec<_>>()
                .join(",")
        ))
        .unwrap();
        assert_eq!(palette.window, [1, 2, 3]);
        assert_eq!(palette.panel, [0x10, 0x20, 0x30]);
    }

    #[test]
    fn hex_and_hsl_are_plain_rgb() {
        assert_eq!(hex([0x12, 0xab, 0x00]), "#12ab00");
        assert_eq!(parse_color("#12ab00"), Some([0x12, 0xab, 0x00]));
        assert_eq!(hsl_rgb(0.0, 1.0, 0.5), [255, 0, 0]);
    }
}
