//! Small RGBA image container shared by the backend and call pipeline.
//!
//! Pixels are rows of premultiplied RGBA bytes, matching the image data the
//! host interfaces expect without exposing a windowing-toolkit type.

/// A premultiplied RGBA image.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct RgbaImage {
    pub width: usize,
    pub height: usize,
    /// Premultiplied RGBA bytes, row-major, four bytes per pixel.
    pub pixels: Vec<u8>,
}

impl RgbaImage {
    /// Builds an image from straight-alpha RGBA bytes, premultiplying them.
    ///
    /// # Panics
    ///
    /// Panics when `rgba` does not hold exactly `width * height * 4` bytes.
    pub fn from_rgba_unmultiplied(size: [usize; 2], rgba: &[u8]) -> Self {
        let [width, height] = size;
        assert_eq!(rgba.len(), width.saturating_mul(height).saturating_mul(4));
        let mut pixels = rgba.to_vec();
        for pixel in pixels.as_chunks_mut::<4>().0 {
            let alpha = u32::from(pixel[3]);
            pixel[0] = ((u32::from(pixel[0]) * alpha + 127) / 255) as u8;
            pixel[1] = ((u32::from(pixel[1]) * alpha + 127) / 255) as u8;
            pixel[2] = ((u32::from(pixel[2]) * alpha + 127) / 255) as u8;
        }
        Self {
            width,
            height,
            pixels,
        }
    }

    /// Builds an image from already premultiplied RGBA bytes.
    ///
    /// # Panics
    ///
    /// Panics when `rgba` does not hold exactly `width * height * 4` bytes.
    pub fn from_rgba_premultiplied(size: [usize; 2], rgba: &[u8]) -> Self {
        let [width, height] = size;
        assert_eq!(rgba.len(), width.saturating_mul(height).saturating_mul(4));
        Self {
            width,
            height,
            pixels: rgba.to_vec(),
        }
    }

    /// Fills an image with one premultiplied RGBA colour.
    pub fn filled(size: [usize; 2], color: [u8; 4]) -> Self {
        let [width, height] = size;
        Self {
            width,
            height,
            pixels: color.repeat(width.saturating_mul(height)),
        }
    }

    /// Image dimensions as `[width, height]`.
    pub fn size(&self) -> [usize; 2] {
        [self.width, self.height]
    }

    /// Whether the image has no pixels.
    pub fn is_empty(&self) -> bool {
        self.width == 0 || self.height == 0
    }
}

#[cfg(test)]
mod tests {
    use super::RgbaImage;

    #[test]
    fn straight_alpha_pixels_are_premultiplied() {
        let image = RgbaImage::from_rgba_unmultiplied([1, 1], &[200, 100, 50, 128]);
        assert_eq!(image.size(), [1, 1]);
        assert_eq!(image.pixels, vec![100, 50, 25, 128]);
    }

    #[test]
    fn premultiplied_pixels_are_kept() {
        let image = RgbaImage::from_rgba_premultiplied([2, 1], &[1, 2, 3, 4, 5, 6, 7, 8]);
        assert_eq!(image.pixels, vec![1, 2, 3, 4, 5, 6, 7, 8]);
        assert_eq!(RgbaImage::filled([2, 2], [0, 0, 0, 255]).pixels.len(), 16);
    }
}
