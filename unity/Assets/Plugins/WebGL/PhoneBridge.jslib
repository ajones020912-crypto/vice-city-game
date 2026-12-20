// The phone: Phone.cs sends its state to the page's HTML phone (WebGLTemplates/ViceCity/phone.js); the page sends
// app commands back with SendMessage('Phone', 'Cmd', ...).
mergeInto(LibraryManager.library, {
  VC_Phone: function (j) { if (window.vcPhone) window.vcPhone(UTF8ToString(j)); },
  // Camera app: the photo Phone.Snap took, as a JPEG data URL ('' if the screen could not be read)
  VC_PhonePhoto: function (u) { if (window.vcPhonePhoto) window.vcPhonePhoto(UTF8ToString(u)); }
});
