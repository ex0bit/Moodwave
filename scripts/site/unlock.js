// Shared by the landing page and the pages behind it; publish_site.py puts it into each of them in place of the
// UNLOCK marker. The landing page asks for the passphrase and keeps it in this browser. The pages behind it only
// use what is kept there; without it they send you to the landing page, which sends you back once it is open.
// Data: PBKDF2-SHA256 -> AES-256-GCM (Web Crypto).
const MW_HOME = new URL(window.MW_LANDING ? "./" : "../", location.href);
const MW_SLOT = "moodwave-pass:" + MW_HOME.pathname;
const mwNorm = p => (p||"").normalize("NFC").trim().toLowerCase().split(/[\s,;_\-]+/).filter(Boolean).join("-");
const mwSaved = () => { try{ return localStorage.getItem(MW_SLOT); }catch(e){ return null; } };
const mwKeep = p => { try{ p ? localStorage.setItem(MW_SLOT, p) : localStorage.removeItem(MW_SLOT); }catch(e){} };
async function mwOpen(env, pass){
  const b64 = s => Uint8Array.from(atob(s), c => c.charCodeAt(0));
  const base = await crypto.subtle.importKey("raw", new TextEncoder().encode(pass), "PBKDF2", false, ["deriveKey"]);
  const key = await crypto.subtle.deriveKey({name:"PBKDF2", salt:b64(env.salt), iterations:env.iter, hash:"SHA-256"},
                                            base, {name:"AES-GCM", length:256}, false, ["decrypt"]);
  return JSON.parse(new TextDecoder().decode(await crypto.subtle.decrypt({name:"AES-GCM", iv:b64(env.iv)}, key, b64(env.ct))));
}
async function mwFetch(file){ const r = await fetch(file, {cache:"no-store"}); if(!r.ok) throw new Error(r.status); return r.json(); }
// off to the landing page, which sends you back here once it is open
const mwAway = () => { location.replace(MW_HOME.href + "#" + location.pathname.replace(/index\.html$/, "").split("/").filter(Boolean).pop()); return new Promise(()=>{}); };
// for the pages behind the landing page: their data
async function moodwaveData(){
  const root = document.documentElement;
  const pass = mwSaved(); if(!pass) return mwAway();
  root.style.visibility = "hidden";
  let env; try{ env = await mwFetch("data.json"); }
  catch(e){ root.style.visibility = ""; document.body.textContent = "Could not load this page's data. Please reload."; return new Promise(()=>{}); }
  let data; try{ data = await mwOpen(env, pass); }catch(e){ mwKeep(null); return mwAway(); }
  root.style.visibility = "";
  const h = document.querySelector("h1"), a = document.createElement("a");   // the way back
  a.href = MW_HOME.href; a.textContent = "←"; a.setAttribute("aria-label", "Moodwave"); a.style.cssText = "color:inherit;text-decoration:none;padding-right:10px"; h.before(a);
  const box = document.createElement("div"); box.style.cssText = getComputedStyle(h).alignSelf === "flex-start" ? "display:flex;align-self:flex-start;align-items:baseline;padding:16px 16px 0" : "display:flex;align-items:baseline";
  a.replaceWith(box); h.style.padding = "0"; box.append(a, h);
  return data;
}
