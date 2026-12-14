import io,json,tempfile,unittest,zipfile
from pathlib import Path
from PIL import Image
from repair_chapter_night_assets import WORLDS, PHASES, ROOT, grade, metrics, plan, repair, healthy, verify_catalog

def jpeg(dark=False):
    im=Image.new("RGB",(320,180))
    im.putdata([(x*255//319,y*255//179,(x+y)*255//498) if not dark else (2,3,4)
                for y in range(180) for x in range(320)])
    b=io.BytesIO();im.save(b,format="JPEG",quality=94);return b.getvalue()

class NightArt(unittest.TestCase):
    def fixture(self,path,bad_donor=False):
        with zipfile.ZipFile(path,"w") as z:
            for world in WORLDS:
                z.writestr(f"{ROOT}/{world}/afternoon.jpg",jpeg(bad_donor))
                for phase in PHASES:z.writestr(f"{ROOT}/{world}/{phase}.jpg",jpeg(True))
            z.writestr("other/world.jpg",jpeg())
            z.writestr("personal-alarms.js",b"unchanged")
    def test_regenerates_only_proven_paths_and_is_idempotent(self):
        with tempfile.TemporaryDirectory() as td:
            path=Path(td)/"app.zip";receipt=Path(td)/"receipt.json"
            self.fixture(path)
            with zipfile.ZipFile(path) as z:
                original={n:z.read(n) for n in z.namelist()};changes,rows=plan(z)
                self.assertEqual(len(changes),12);self.assertEqual(len(rows),12)
                self.assertTrue(all(not healthy(x["before"]) and healthy(x["after"]) for x in rows))
            repair(path,receipt)
            self.assertEqual(json.loads(receipt.read_text())["count"],12)
            with zipfile.ZipFile(path) as z:
                self.assertEqual(set(z.namelist()),set(original))
                for n in original:self.assertEqual(z.read(n),changes.get(n,original[n]))
                for world in WORLDS:
                    self.assertNotEqual(z.read(f"{ROOT}/{world}/night.jpg"),z.read(f"{ROOT}/{world}/late.jpg"))
                self.assertEqual(plan(z)[0],{})
            prior=path.read_bytes();repair(path,receipt);self.assertEqual(path.read_bytes(),prior)
    def test_unusable_source_fails_without_modifying_archive(self):
        with tempfile.TemporaryDirectory() as td:
            path=Path(td)/"app.zip";self.fixture(path,True);prior=path.read_bytes()
            with self.assertRaises(ValueError):repair(path,Path(td)/"receipt.json")
            self.assertEqual(path.read_bytes(),prior)
    def test_complete_catalogue_rejects_unrelated_dark_asset(self):
        with tempfile.TemporaryDirectory() as td:
            path=Path(td)/"app.zip";receipt=Path(td)/"receipt.json"
            index="const CHAPTERS={\n"+",\n".join(w+":{name:'fixture'}" for w in WORLDS)+"\n};"
            with zipfile.ZipFile(path,"w") as z:
                for world in WORLDS:
                    for phase in ("dawn","morning","noon","afternoon","night","late","preview"):
                        dark=phase in PHASES or (world==WORLDS[0] and phase=="dawn")
                        z.writestr(f"{ROOT}/{world}/{phase}.jpg",jpeg(dark))
            before=path.read_bytes()
            with self.assertRaisesRegex(ValueError,"remains nearly black"):repair(path,receipt,index)
            self.assertEqual(path.read_bytes(),before)
    def test_distinct_night_grades_preserve_dimensions_and_detail(self):
        donor=jpeg()
        a,b=grade(donor,"night"),grade(donor,"late")
        self.assertNotEqual(a,b)
        self.assertEqual(grade(donor,"night"),a)
        for data in (a,b):
            result=metrics(data)
            self.assertEqual((result["width"],result["height"]),(320,180))
            self.assertGreater(result["range"],25)
        self.assertGreater(metrics(a)["mean"],metrics(b)["mean"])

if __name__=="__main__":unittest.main()
