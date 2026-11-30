//! Host-provided file picking.
//!
//! The worker only describes the dialog it needs. A desktop shell installs a
//! picker callback; without one, picking is cancelled. This keeps platform
//! dialogs out of the core while preserving the worker's command flow.

use std::path::PathBuf;
use std::sync::{Arc, RwLock};

/// What kind of dialog the worker needs.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Kind {
    File,
    Files,
    Folder,
    Save,
}

/// A complete file-picker request.
#[derive(Clone, Debug)]
pub struct Request {
    pub kind: Kind,
    pub title: Option<String>,
    pub filters: Vec<(String, Vec<String>)>,
    pub file_name: Option<String>,
    pub directory: Option<PathBuf>,
}

/// The host's picker implementation. `Save` and single-choice kinds use the
/// first returned path; `Files` may use all of them.
pub type Handler = Arc<dyn Fn(&Request) -> Vec<PathBuf> + Send + Sync>;

static HANDLER: RwLock<Option<Handler>> = RwLock::new(None);

/// Installs the process-wide picker handler. Passing `None` restores the
/// cancelled-by-default behavior used by tests and headless consumers.
pub fn set_handler(handler: Option<Handler>) {
    *HANDLER
        .write()
        .unwrap_or_else(|poisoned| poisoned.into_inner()) = handler;
}

/// Builder matching the worker's file-dialog needs without naming a
/// platform toolkit.
#[derive(Clone, Debug, Default)]
pub struct FileDialog {
    title: Option<String>,
    filters: Vec<(String, Vec<String>)>,
    file_name: Option<String>,
    directory: Option<PathBuf>,
}

impl FileDialog {
    pub fn new() -> Self {
        Self::default()
    }

    pub fn set_title(mut self, title: impl Into<String>) -> Self {
        self.title = Some(title.into());
        self
    }

    pub fn add_filter(mut self, name: impl Into<String>, extensions: &[&str]) -> Self {
        self.filters.push((
            name.into(),
            extensions
                .iter()
                .map(|extension| (*extension).to_owned())
                .collect(),
        ));
        self
    }

    pub fn set_file_name(mut self, name: impl Into<String>) -> Self {
        self.file_name = Some(name.into());
        self
    }

    pub fn set_directory(mut self, directory: impl Into<PathBuf>) -> Self {
        self.directory = Some(directory.into());
        self
    }

    pub fn pick_file(self) -> Option<PathBuf> {
        self.run(Kind::File).into_iter().next()
    }

    pub fn pick_files(self) -> Option<Vec<PathBuf>> {
        let paths = self.run(Kind::Files);
        (!paths.is_empty()).then_some(paths)
    }

    pub fn pick_folder(self) -> Option<PathBuf> {
        self.run(Kind::Folder).into_iter().next()
    }

    pub fn save_file(self) -> Option<PathBuf> {
        self.run(Kind::Save).into_iter().next()
    }

    fn run(self, kind: Kind) -> Vec<PathBuf> {
        let request = Request {
            kind,
            title: self.title,
            filters: self.filters,
            file_name: self.file_name,
            directory: self.directory,
        };
        let handler = HANDLER
            .read()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clone();
        handler.map_or_else(Vec::new, |handler| handler(&request))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_host_handler_receives_the_complete_request() {
        set_handler(Some(Arc::new(|request| {
            assert_eq!(request.kind, Kind::Save);
            assert_eq!(request.title.as_deref(), Some("Save attachment"));
            assert_eq!(request.file_name.as_deref(), Some("photo.jpg"));
            vec![PathBuf::from("chosen.jpg")]
        })));
        let path = FileDialog::new()
            .set_title("Save attachment")
            .set_file_name("photo.jpg")
            .save_file();
        set_handler(None);
        assert_eq!(path, Some(PathBuf::from("chosen.jpg")));
        assert!(FileDialog::new().pick_file().is_none());
    }
}
