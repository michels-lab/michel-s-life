from pathlib import Path
import json,re,unittest
ROOT=Path(__file__).resolve().parents[1]
class RecoveryContract(unittest.TestCase):
 def test_exact_shared_policy_and_boot_guard(self):
  html=(ROOT/'src/MichelsLife/frontend/index.html').read_text()
  allowed=set(json.loads(re.search(r'const MLV_SHARED_STORAGE_KEYS=new Set\((\[[^\]]+\])\);',html).group(1)))
  native=(ROOT/'src/MichelsLife/WindowsRecoveryStore.cs').read_text()
  keys=set(re.findall(r'"([^"]+)"',native.split('HashSet<string> Shared=',1)[1].split('};',1)[0]))
  self.assertEqual(keys,allowed)
  bridge=(ROOT/'src/MichelsLife/NativeDurableCheckpoint.cs').read_text()
  for marker in ('owner!==account','policy.capture()','__MLVRecoveryMissingAtBoot','_review||!r.GetProperty("meaningful")','_store.SaveAsync(scope'):
   self.assertIn(marker,bridge)
  for forbidden in ('localStorage.clear','sync(\'upload','restore('):
   self.assertNotIn(forbidden,bridge)
  host=(ROOT/'src/MichelsLife/Program.cs').read_text()
  self.assertLess(host.index('NativeDurableCheckpoint.BootScript'),host.index('await _startupSurface.NavigateAndRevealAsync'))
  self.assertIn('if (!NativeVisualProbe.Active) await',host)
  self.assertIn('if(!_bootChecked)',bridge)
  self.assertIn('_scope!=chosenScope',bridge)
  self.assertIn('Unpack(scope,await File.ReadAllTextAsync(previous))',native)
  self.assertIn("localStorage.setItem('michelsLife.restoreReview.v1'",bridge)
  self.assertIn('_store.FreezeExisting()',bridge)
  self.assertIn('_store.ReviewPending(scope)',bridge)
  self.assertIn('if(ReviewPending(owner))return false',native)
  self.assertIn('PreserveAndResumeAsync',native)
  self.assertIn('importRecovery',bridge)
  self.assertIn('ListCopies(chosenScope)',bridge)
  self.assertIn('selected.Archive',bridge)
  self.assertIn('candidate.Saved!=selected.Saved',bridge)
  self.assertIn('Interval=2000',bridge)
  self.assertIn('_capture is {IsCompleted:false}',bridge)
  self.assertLess(bridge.index('_store.FreezeExisting()'),bridge.index('_bootChecked=true'))
  self.assertIn('await _recovery.FlushAsync()', (ROOT/'src/MichelsLife/DesktopShell.cs').read_text())
  self.assertIn('nativeRecovery.scope!==scope',html)
  self.assertIn("const r=nativeRecovery===null?await bridge('importPortable'):nativeRecovery",html)
if __name__=='__main__':unittest.main()
