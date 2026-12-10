# Writes _x.html: a copy of index.html that exposes a few internals (height field, colliders, sky/water
# uniforms) on window.__vc.__exp for the export scripts. _x.html is git-ignored via .git/info/exclude.
import sys
s = open('index.html').read()
a = "document.getElementById('cont')&&(document.getElementById('cont').onclick=()=>window.__vcBegin(true));\n})();"
assert s.count(a) == 1, 'anchor not found: update make-export-page.py'
s = s.replace(a, a.replace("\n})();", "\ntry{G.__exp={heightAt,colAll,WS,waterU,skyU,WL,renderer,makeCarVisual,CAR_TYPES,roads,nodes,REGIONS,LIM,CYC,zoneName,sigHeadNeeded,get makeHuman(){return makeHuman},get setHumanLook(){return setHumanLook},get randomHumanOpts(){return randomHumanOpts},get BLD(){return typeof BLD!=='undefined'?BLD:null},get radarMap(){return typeof prepareRadarMap==='function'?prepareRadarMap():null},get shoreZ(){return typeof shoreZ!=='undefined'?shoreZ:null},get INT(){return typeof INT!=='undefined'?INT:null},get doors(){return typeof doors!=='undefined'?doors:null},get SHOP_NAMES(){return typeof SHOP_NAMES!=='undefined'?SHOP_NAMES:null},get HOSP(){return typeof HOSP!=='undefined'?HOSP:null},get MISSIONS(){return typeof MISSIONS!=='undefined'?MISSIONS:null}};}catch(e){console.error('exp',e)}\n})();"), 1)
open('_x.html', 'w').write(s)
