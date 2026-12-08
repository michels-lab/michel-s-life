#!/usr/bin/env python3
from pathlib import Path
import argparse
import re

LOADER_MARKER = '<script src="i18n.js" data-mlv-i18n="v1"></script>'
FOCUS_LOADER_MARKER = '<script src="focus-immersive.js" data-mlv-focus-immersive="v1"></script>'
ALARM_LOADER_MARKER = '<script src="personal-alarms.js" data-mlv-personal-alarms="v1"></script>'
MOTIVATION_LOADER_MARKER = '<script src="motivation-immersive.js" data-mlv-motivation="v1"></script>'
GUARD_ATTR = 'data-mlv-language-guard="v1"'
GUARD_SCRIPT = r'''<script data-mlv-language-guard="v1">
(function(){
  if(window.__MLV_LANGUAGE_GUARD__)return;
  window.__MLV_LANGUAGE_GUARD__=true;

  function applyChoice(target){
    var value=target&&target.getAttribute&&target.getAttribute('data-mlv-language-choice');
    if(value!=='en'&&value!=='es')return;
    var apply=function(){
      if(window.MichelsLifeI18n&&window.MichelsLifeI18n.setLanguage){
        window.MichelsLifeI18n.setLanguage(value,{userInitiated:true});
      }else{
        setTimeout(apply,25);
      }
    };
    apply();
  }

  // Run before Settings/app-wide capture listeners so a language button cannot
  // be rerendered away before its own handler executes.
  window.addEventListener('pointerdown',function(event){
    var target=event.target&&event.target.closest
      ? event.target.closest('[data-mlv-language-choice]')
      : null;
    if(!target)return;
    event.preventDefault();
    event.stopImmediatePropagation();
    applyChoice(target);
  },true);

  // Keyboard activation gets the same early protection.
  window.addEventListener('keydown',function(event){
    if(event.key!=='Enter'&&event.key!==' ')return;
    var target=event.target&&event.target.closest
      ? event.target.closest('[data-mlv-language-choice]')
      : null;
    if(!target)return;
    event.preventDefault();
    event.stopImmediatePropagation();
    applyChoice(target);
  },true);
})();
</script>'''

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--index', required=True)
    args = ap.parse_args()

    path = Path(args.index)
    original = path.read_bytes()
    text = original.decode('utf-8').replace('\r\n', '\n').replace('\r', '\n')

    if GUARD_ATTR not in text:
        match = re.search(r'<head\b[^>]*>', text, flags=re.I)
        if not match:
            raise SystemExit('index.html has no <head> marker for early language guard')
        # Keep the document encoding declaration first. A late <meta charset>
        # after executing JS can provoke a browser encoding reparse while
        # consuming this 2 MB legacy inline-script document.
        charset = re.search(r'<meta\s+charset\s*=\s*["\']?utf-?8["\']?\s*/?>', text, flags=re.I)
        if not charset or charset.start() < match.end():
            raise SystemExit('canonical index must declare UTF-8 in <head>')
        if re.search(r'<(?:script|style)\b', text[match.end():charset.start()], flags=re.I):
            raise SystemExit('UTF-8 declaration must precede scripts and styles')
        pos = charset.end()
        text = text[:pos] + '\n' + GUARD_SCRIPT + text[pos:]

    # Publish one ordered loader block in the head. Remove standalone loader
    # lines completely so retries do not accumulate blank lines.
    loaders = (LOADER_MARKER, MOTIVATION_LOADER_MARKER, FOCUS_LOADER_MARKER, ALARM_LOADER_MARKER)
    for loader in loaders:
        text = re.sub(r'(?m)^[ \t]*' + re.escape(loader) + r'[ \t]*\n', '', text)
        text = text.replace(loader, '')

    head_close = re.search(r'</head\s*>', text, flags=re.I)
    if not head_close:
        raise SystemExit('index.html has no </head> marker for i18n loader')
    before_head_close = text[:head_close.start()]
    if not before_head_close.endswith('\n'):
        before_head_close += '\n'
    text = before_head_close + '\n'.join(loaders) + '\n' + text[head_close.start():]

    generated = text.encode('utf-8')
    if generated != original:
        path.write_bytes(generated)
        print('ensured early language guard + i18n loader')
    else:
        print('early language guard + i18n loader already present')

if __name__ == '__main__':
    main()
