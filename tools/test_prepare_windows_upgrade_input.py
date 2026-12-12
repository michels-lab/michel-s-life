import hashlib
import json
from pathlib import Path
import tempfile
import unittest
from prepare_windows_upgrade_input import pin_for, prepare, verify, PIN_FILE

def sha(data):
    return hashlib.sha256(data).hexdigest()

class Predecessor(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.directory=Path(self.tmp.name)/"prior"
        self.setup=b"synthetic predecessor bytes"
        self.name="MichelsLife-Setup-v3.0.237.exe"
        self.sidecar=(sha(self.setup)+"  "+self.name+"\n").encode()
        self.pin={"version":"3.0.237","tag":"v3.0.237","setup":sha(self.setup),"sidecar":sha(self.sidecar)}
        self.calls=[]
    def fake(self,url,target,seconds):
        self.calls.append((url,seconds))
        target.write_bytes(self.sidecar if target.name.endswith(".sha256") else self.setup)
    def test_current_real_pins_and_synthetic_acquisition(self):
        real=json.loads(PIN_FILE.read_text())
        self.assertEqual(pin_for("3.0.238",real)["version"],"3.0.237")
        self.assertEqual(pin_for("3.0.239",real),{"version":"3.0.238","tag":"v3.0.238","setup":"7ff4b8e8acbde05d3dc1db0055604860f22ca4b351364d4073423eb1cef2a448","sidecar":"963135f642e584becfd8492879e7daf565d1ab89313eaa36e99b074305554f65"})
        self.assertEqual(pin_for("3.0.238",{"3.0.238":self.pin}),self.pin)
        result=prepare(self.directory,self.pin,self.fake)
        self.assertEqual(result["prior_setup_sha256"],self.pin["setup"])
        self.assertTrue(self.calls[0][0].endswith(".sha256"))
        self.assertEqual([c[1] for c in self.calls],[45,240])
        self.assertEqual(result,verify(self.directory,self.pin))
    def test_bad_sidecar_never_downloads_setup(self):
        self.sidecar=b"wrong"
        with self.assertRaises(ValueError):prepare(self.directory,self.pin,self.fake)
        self.assertEqual(len(self.calls),1)
    def test_wrong_setup_never_qualifies(self):
        self.setup=b"wrong"
        with self.assertRaises(ValueError):prepare(self.directory,self.pin,self.fake)
    def test_wrong_tag_or_version_or_missing_pin(self):
        for pin in [{**self.pin,"tag":"v3.0.236"},{**self.pin,"version":"3.0.236"},{**self.pin,"tag":"../../latest"}]:
            with self.assertRaises(ValueError):pin_for("3.0.238",{"3.0.238":pin})
        with self.assertRaises(ValueError):pin_for("3.0.239",{"3.0.238":self.pin})
    def test_sidecar_digest_alone_cannot_change_filename(self):
        self.sidecar=(sha(self.setup)+"  another.exe\n").encode()
        self.pin["sidecar"]=sha(self.sidecar)
        with self.assertRaises(ValueError):prepare(self.directory,self.pin,self.fake)
    def test_existing_directory_not_reused(self):
        self.directory.mkdir()
        with self.assertRaises(FileExistsError):prepare(self.directory,self.pin,self.fake)
        self.assertEqual(self.calls,[])

if __name__=="__main__":unittest.main()
