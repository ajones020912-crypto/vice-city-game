// Home Screen / app icon for the Unity page: the browser site's own start screen (palm-sunset background and the
// "3D vice city" logo, as it looks when you first load in), with the buttons and text hidden, cropped to a square.
// Usage (repo root served over HTTP): node make_icon.js <base_url> <out_dir>
const {chromium} = require('playwright'), path = require('path'), fs = require('fs');
const [base, out] = [process.argv[2] || 'http://localhost:8765', process.argv[3] || '.'];
(async () => {
  fs.mkdirSync(out, {recursive: true});
  const b = await chromium.launch();
  const p = await b.newPage({viewport: {width: 1024, height: 1024}});
  await p.route(/\.js(\?|$)/, r => r.request().url().includes('/js/') ? r.abort() : r.continue());   // menu only, no game
  await p.goto(base + '/index.html'); await p.waitForTimeout(3000);
  await p.addStyleTag({content: '.home-actions,.home-status,.home-foot,.home-kicker,.home-title,.home-sub,#loadmsg{visibility:hidden!important}' +
    '.home-card{background:none!important;box-shadow:none!important;border:0!important}'});
  await p.waitForTimeout(500);
  await p.screenshot({path: path.join(out, 'icon-1024.png')});
  await b.close();
})();
