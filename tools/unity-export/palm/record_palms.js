const {chromium}=require('playwright');(async()=>{const b=await chromium.launch({args:['--use-gl=swiftshader','--enable-webgl','--ignore-gpu-blocklist']});const p=await b.newPage({viewport:{width:800,height:500}});
const needle='function palm(x,z,s=1,place=true){const rot=rnd()*TAU,bx=Math.cos(rot)*PALM.top[0]*s,bz=Math.sin(rot)*PALM.top[0]*s;';
await p.route(/\/(index\.html)?(\?.*)?$/,async r=>{const res=await r.fetch();let t=await res.text();if(!t.includes(needle))console.log('NEEDLE MISSING');
 t=t.replace(needle,needle+'if(place)(window.__palms||(window.__palms=[])).push([+x.toFixed(2),+_yOff.toFixed(2),+z.toFixed(2),+s.toFixed(3),+rot.toFixed(4)]);');
 await r.fulfill({response:res,body:t,headers:{...res.headers(),'content-type':'text/html'}})});
await p.goto('http://localhost:8792/index.html');await p.waitForTimeout(30000);
const n=await p.evaluate(()=>(window.__palms||[]).length);console.log('palms',n);
require('fs').writeFileSync(process.argv[2],JSON.stringify(await p.evaluate(()=>window.__palms||[])));await b.close()})();
