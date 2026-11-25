// Flushes Application.persistentDataPath (IDBFS) to IndexedDB so saves survive a page reload.
mergeInto(LibraryManager.library, {
  SkiSafe_SyncFS: function () {
    if (typeof FS === 'undefined' || !FS.syncfs) return;
    FS.syncfs(false, function (err) {
      if (err) console.warn('[SkiSafe] storage: syncfs failed', err);
    });
  }
});
