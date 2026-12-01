let enabled = false, excluded=true;
const siteKey="exclude."+location.hostname;
chrome.storage.local.get(siteKey).then(state=>{excluded=!!state[siteKey];});
chrome.storage.local.get("capture").then(state => { enabled = state.capture !== false; });
chrome.storage.onChanged.addListener((changes, area) => {
  if (area === "local" && changes[siteKey]) excluded=!!changes[siteKey].newValue;
  if (area === "local" && changes.capture) enabled = changes.capture.newValue !== false;
});
document.addEventListener("click", async event => {
  if (excluded || !enabled || !event.isTrusted || event.defaultPrevented || event.button !== 0 ||
      event.ctrlKey || event.shiftKey || event.altKey || event.metaKey || chrome.extension.inIncognitoContext) return;
  const link = event.composedPath().find(node => node instanceof HTMLAnchorElement);
  if (!link || !/^https?:\/\//i.test(link.href)) return;
  const url = new URL(link.href);
  if (!link.hasAttribute("download") && !/\.(msi|exe|zip|7z|rar|iso|tar|gz|xz|deb|rpm)$/i.test(url.pathname)) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  try {
    const result = await chrome.runtime.sendMessage({action:"link",url:url.href,name:link.download || ""});
    if (result?.ok) return;
  } catch {}
  link.click();
}, true);
