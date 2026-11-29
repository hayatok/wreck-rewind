mergeInto(LibraryManager.library, {
  WreckRewindChooseMapFile__deps: ['$FS'],
  WreckRewindChooseMapFile: function (receiverAddress) {
    var receiver = UTF8ToString(receiverAddress);
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.osm,.xml,text/xml,application/xml';
    input.style.display = 'none';
    document.body.appendChild(input);
    input.addEventListener('cancel', function () { input.remove(); }, { once: true });
    input.addEventListener('change', function () {
      var file = input.files[0];
      input.remove();
      if (!file) return;
      if (file.size > 28000000) {
        SendMessage(receiver, 'WebMapFileError', 'OSMファイルが大きすぎます。約800m四方に切り出してください。');
        return;
      }
      file.arrayBuffer().then(function (bytes) {
        FS.writeFile('/wreck-rewind-upload.osm', new Uint8Array(bytes));
        SendMessage(receiver, 'WebMapFileSelected', file.name);
      }).catch(function () {
        SendMessage(receiver, 'WebMapFileError', 'OSMファイルを読み込めませんでした。');
      });
    }, { once: true });
    input.click();
  }
});
