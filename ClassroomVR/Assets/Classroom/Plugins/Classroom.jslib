mergeInto(LibraryManager.library, {
  ClassroomDownload: function (name, data, size) {
    var blob = new Blob([HEAPU8.slice(data, data + size)], { type: 'application/zip' });
    var a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = UTF8ToString(name);
    document.body.appendChild(a); a.click(); a.remove(); setTimeout(function () { URL.revokeObjectURL(a.href); }, 60000);
  },
  ClassroomCopy: function (text) {
    var t = UTF8ToString(text);
    var ask = function () { window.prompt('Copy this link:', t); };
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(t).catch(ask); else ask();
  }
});
