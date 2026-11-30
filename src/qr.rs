//! Pairing QR code matrix generation.
//!
//! Rendering is left to the host interface; this module exposes the module
//! matrix and quiet-zone size needed to draw it sharply at any scale.

/// QR quiet-zone width in modules.
pub const QUIET: usize = 4;

/// A QR code as rows of dark and light modules.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Qr {
    width: usize,
    dark: Vec<bool>,
}

impl Qr {
    /// Encodes `text`, returning `None` when it does not fit in a QR code.
    pub fn encode(text: &str) -> Option<Self> {
        let code = qrcode::QrCode::new(text.as_bytes()).ok()?;
        let width = code.width();
        let dark = code
            .to_colors()
            .into_iter()
            .map(|color| color == qrcode::Color::Dark)
            .collect();
        Some(Self { width, dark })
    }

    /// Modules along one side, without the quiet zone.
    pub fn width(&self) -> usize {
        self.width
    }

    /// Modules along one side including the quiet zone on every side.
    pub fn width_with_quiet_zone(&self) -> usize {
        self.width + 2 * QUIET
    }

    /// Whether the module at `(x, y)` is dark, without quiet-zone offsets.
    pub fn is_dark(&self, x: usize, y: usize) -> bool {
        x < self.width && y < self.width && self.dark[y * self.width + x]
    }

    /// The module rows without a quiet zone.
    pub fn modules(&self) -> &[bool] {
        &self.dark
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn encodes_a_linking_string() {
        let qr = Qr::encode("2@abcdefghijklmnopqrstuvwxyz,ABCDEFGHIJKLMNOPQRSTUVWXYZ,0123456789,=")
            .expect("encodes");
        assert!(qr.width() >= 21);
        assert_eq!(qr.modules().len(), qr.width() * qr.width());
        assert!(qr.is_dark(0, 0));
        assert_eq!(qr.width_with_quiet_zone(), qr.width() + 2 * QUIET);
    }
}
