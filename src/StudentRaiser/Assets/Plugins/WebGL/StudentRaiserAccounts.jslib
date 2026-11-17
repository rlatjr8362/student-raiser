mergeInto(LibraryManager.library, {
  SRAccountArchiveWrite: function(value) {
    try {
      var key = 'student-raiser.progress.v1';
      var old = localStorage.getItem(key);
      if (old) localStorage.setItem(key + '.previous', old);
      localStorage.setItem(key, UTF8ToString(value));
    } catch (_) {}
  },
  SRAccountArchiveRead: function(previous) {
    var value = '';
    try { value = localStorage.getItem('student-raiser.progress.v1' + (previous ? '.previous' : '')) || ''; } catch (_) {}
    var pointer = _malloc(lengthBytesUTF8(value) + 1);
    stringToUTF8(value, pointer, lengthBytesUTF8(value) + 1);
    return pointer;
  },
  SRAccountSessionWrite: function(value) {
    try { sessionStorage.setItem('student-raiser.account-session.v1', UTF8ToString(value)); } catch (_) {}
  },
  SRAccountSessionRead: function() {
    var value = '';
    try { value = sessionStorage.getItem('student-raiser.account-session.v1') || ''; } catch (_) {}
    var pointer = _malloc(lengthBytesUTF8(value) + 1);
    stringToUTF8(value, pointer, lengthBytesUTF8(value) + 1);
    return pointer;
  },
  SRAccountDownload: function(value) {
    var blob = new Blob([UTF8ToString(value)], { type: 'application/json' });
    var url = URL.createObjectURL(blob);
    var link = document.createElement('a');
    link.href = url; link.download = 'student-raiser-save.json'; link.click();
    setTimeout(function() { URL.revokeObjectURL(url); }, 10000);
  },
  SRAccountRestart: function() { window.location.reload(); },
  SRAccountUpload: function() {
    var input = document.createElement('input');
    input.type = 'file'; input.accept = '.json,.txt,application/json,text/plain';
    input.onchange = function() {
      var file = input.files && input.files[0];
      if (!file || file.size > 1048576) return;
      var reader = new FileReader();
      reader.onload = function() {
        SendMessage('Accounts and save backup', 'ReceiveBackup', String(reader.result));
      };
      reader.readAsText(file);
    };
    input.click();
  }
});
