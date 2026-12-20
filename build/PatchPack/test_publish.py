import base64
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
from unittest.mock import Mock, patch

import publish as pub


class LocalRelease:
    def __init__(self, initial):
        self.files = {}
        self.operations = []
        self.fail = False
        for path in initial.iterdir():
            self.upload(path, "")
        self.operations.clear()

    def assets(self):
        return {name: dict(name=name, id=index, digest="sha256:" + pub.digest(data), label=label)
                for name, (index, data, label) in self.files.items()}

    def upload(self, path, label):
        if path.name in self.files:
            raise FileExistsError(path.name)
        self.operations.append(path.name)
        self.files[path.name] = (len(self.files), path.read_bytes(), label)

    def rename(self, asset, name):
        if self.fail and name == pub.CATALOG and asset["name"].endswith(".pending"):
            self.fail = False
            raise OSError("interrupted")
        if name in self.files:
            raise FileExistsError(name)
        self.operations.append(name)
        old = next(key for key, item in self.files.items() if item[0] == asset["id"])
        self.files[name] = self.files.pop(old)

    def download(self, name):
        return self.files[name][1]


MOD = "henpemaz_rainmeadow"


class CatalogDownload(unittest.TestCase):
    def test_cached_catalog_after_publication(self):
        release = Mock(spec=LocalRelease)
        current = b"new catalog"
        asset = dict(name=pub.CATALOG, digest="sha256:" + pub.digest(current))
        with patch.object(pub.time, "sleep") as delay:
            def cached(name):
                return current if sum(c.args[0] for c in delay.call_args_list) >= 60 else b"previous"
            release.download.side_effect = cached
            self.assertEqual(current, pub.checked_download(release, asset))
            release.download.side_effect = None
            release.download.return_value = b"previous"
            with self.assertRaisesRegex(ValueError, "differs"):
                pub.checked_download(release, asset)


class Publication(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        os.environ.setdefault("DOTNET_ROLL_FORWARD", "Major")
        scratch = pub.ROOT / ".tmp"
        scratch.mkdir(exist_ok=True)
        tmp = tempfile.TemporaryDirectory(dir=scratch)
        cls.addClassCleanup(tmp.cleanup)
        cls.root = Path(tmp.name)
        pub.build(pub.PROJECT)
        cls.dll = pub.assembly_for(MOD)
        cls.key = subprocess.check_output(["openssl", "genpkey", "-algorithm", "RSA", "-quiet"])
        public = cls.root / "key.json"
        pub.tool("public-key", "/dev/stdin", public, key=cls.key)
        cls.enterClassContext(patch.object(pub, "KEY", public))
        cls.enterClassContext(patch.object(pub, "assembly_for", return_value=cls.dll))
        cls.initial = cls.root / "initial"
        pub.tool("prepare", "/dev/stdin", "1", cls.initial, "--initial", "--withdraw", "other", "7",
                 "--withdraw", MOD, "4", key=cls.key)

    def setUp(self):
        self.release = LocalRelease(self.initial)

    def prepare(self, action):
        tmp = tempfile.TemporaryDirectory(dir=self.root)
        self.addCleanup(tmp.cleanup)
        work = Path(tmp.name)
        assets = self.release.assets()
        result = pub.prepare(self.release, assets, work, action, MOD, lambda: self.key)
        if result:
            return self.release, assets, work, *result, "a" * 40, action

    def current(self):
        catalog = json.loads(self.release.download(pub.CATALOG))
        entries = {x["ModId"]: x for x in catalog["Entries"]}
        self.assertEqual(7, entries["other"]["Revision"])
        self.assertEqual((self.initial / (entries["other"]["Sha256"] + ".rwpack")).read_bytes(),
                         self.release.download(entries["other"]["Sha256"] + ".rwpack"))
        pack = json.loads(self.release.download(entries[MOD]["Sha256"] + ".rwpack"))
        return catalog["Revision"], pack["Revision"], pack["Assembly"]

    def test_update_withdraw_and_rollback(self):
        pub.promote(*self.prepare("publish"))
        self.assertTrue(self.release.operations[0].endswith(".rwpack"))
        self.assertEqual(pub.CATALOG, self.release.operations[-1])
        catalog, revision, dll = self.current()
        self.assertEqual((2, 5), (catalog, revision))
        self.assertTrue(dll)
        self.assertIsNone(self.prepare("publish"))
        pub.promote(*self.prepare("withdraw"))
        self.assertEqual((3, 6, ""), self.current())
        pub.promote(*self.prepare("rollback"))
        self.assertEqual((4, 7, dll), self.current())

    def test_beta_requires_api_four_through_rollback(self):
        with tempfile.TemporaryDirectory(dir=self.root.parent) as tmp:
            project = Path(tmp)
            source = pub.ROOT / "patches/RainMeadow"
            for name in ("RWCompanion.Patches.csproj", "MeadowPatch.cs", "MeadowDefinitions.cs", "LanTimeout.cs", "patches.xml"):
                shutil.copy2(source / name, project)
            manifest = project / "patches.xml"
            tree = ET.parse(manifest)
            for patch_node in tree.findall("patch"):
                if patch_node.get("number") == "1":
                    patch_node.set("beta", "true")
                else:
                    tree.getroot().remove(patch_node)
            tree.write(manifest, encoding="utf-8")
            pub.build(project)
            dll = Path(pub.run("dotnet", "msbuild", project, "-p:Configuration=Release", "-getProperty:TargetPath"))
            with self.assertRaises(subprocess.CalledProcessError):
                pub.tool("sign", "/dev/stdin", MOD, "5", project / "bad.rwpack", dll, "3", key=self.key)
            with patch.object(pub, "assembly_for", return_value=dll):
                update = self.prepare("publish")
                package = json.loads(update[4].read_bytes())
                self.assertEqual(4, package["MinimumLoaderApi"])
                self.assertEqual(1, sum(p["Beta"] for p in pub.definitions(package)))
                pub.promote(*update)
            withdrawal = self.prepare("withdraw")
            self.assertEqual(3, json.loads(withdrawal[4].read_bytes())["MinimumLoaderApi"])
            pub.promote(*withdrawal)
            restored = json.loads(self.prepare("rollback")[4].read_bytes())
            self.assertEqual(4, restored["MinimumLoaderApi"])
            self.assertEqual(pub.definitions(package), pub.definitions(restored))

            # A retired shared fix can leave its abstract base in an otherwise local pack.
            (project / "SharedBase.cs").write_text(
                "public abstract class SharedBase : RainWorldCompanion.LiveProtocol.IPeerModPatch {"
                "public abstract bool HasCompatiblePeers { get; }"
                "public abstract RainWorldCompanion.LiveProtocol.PatchDefinition Definition { get; }"
                "public abstract System.IDisposable Apply(System.Reflection.Assembly target); }")
            pub.build(project)
            leftover = project / "leftover.rwpack"
            pub.tool("sign", "/dev/stdin", MOD, "6", leftover, dll, key=self.key)
            self.assertEqual(5, json.loads(leftover.read_bytes())["MinimumLoaderApi"])

    def test_shared_patches_need_peer_support_through_rollback(self):
        with self.assertRaises(subprocess.CalledProcessError):
            pub.tool("sign", "/dev/stdin", MOD, "5", self.root / "bad-api.rwpack", self.dll, "4", key=self.key)
        update = self.prepare("publish")
        package = json.loads(update[4].read_bytes())
        self.assertEqual(5, package["MinimumLoaderApi"])
        self.assertTrue(any(p["Scope"] == "shared" for p in pub.definitions(package)))
        pub.promote(*update)
        pub.promote(*self.prepare("withdraw"))
        restored = json.loads(self.prepare("rollback")[4].read_bytes())
        self.assertEqual(5, restored["MinimumLoaderApi"])
        self.assertEqual(pub.definitions(package), pub.definitions(restored))

    def test_beta_promotion_requires_revision_bump(self):
        def pack(**fields):
            data = json.dumps([dict(Number=1, Id="example", **fields)]).encode()
            return {"Definitions": base64.b64encode(data)}

        stable = pack(Revision=1, Beta=False)
        beta = pack(Revision=1, Beta=True)
        self.assertFalse(pub.validate_update(pack(Revision=1), stable))
        with self.assertRaisesRegex(ValueError, "Increase the revision"):
            pub.validate_update(beta, stable)
        self.assertTrue(pub.validate_update(beta, pack(Revision=2, Beta=False)))

    def test_mirror_retry_and_divergence(self):
        mirror = LocalRelease(self.initial)
        pub.promote(*self.prepare("publish"))
        with self.assertRaisesRegex(ValueError, "behind"):
            pub.sync(self.release, mirror, self.root / "check", dry_run=True)
        self.assertEqual([], mirror.operations)
        mirror.fail = True
        with self.assertRaisesRegex(OSError, "interrupted"):
            pub.sync(self.release, mirror, self.root / "broken")
        self.assertEqual(1, json.loads(mirror.download(pub.CATALOG))["Revision"])
        pub.sync(self.release, mirror, self.root / "retry")
        self.assertEqual(self.release.download(pub.CATALOG), mirror.download(pub.CATALOG))
        self.assertEqual(1, sum(n.endswith(".rwpack") for n in mirror.operations))
        mirror.operations.clear()
        pub.sync(self.release, mirror, self.root / "equal")
        self.assertEqual([], mirror.operations)
        with self.assertRaisesRegex(ValueError, "divergence"):
            pub.sync(LocalRelease(self.initial), mirror, self.root / "older")
        self.assertEqual([], mirror.operations)

    def test_interrupted_swap_restores_catalog_and_retry_reuses_pack(self):
        args = self.prepare("publish")
        self.release.fail = True
        with self.assertRaisesRegex(OSError, "interrupted"):
            pub.promote(*args)
        self.assertEqual((1, 4, ""), self.current())
        pub.promote(*self.prepare("publish"))
        self.assertEqual(1, sum(name.endswith(".rwpack") for name in self.release.operations))
        self.assertEqual((2, 5), self.current()[:2])

    def test_restart_after_process_exit_between_renames(self):
        release, assets, work, number, pack, *_ = self.prepare("publish")
        release.upload(pack, "pack")
        pending = work / f"catalog-{number}.pending"
        pending.write_bytes((work / "next" / pub.CATALOG).read_bytes())
        release.upload(pending, "catalog")
        release.rename(assets[pub.CATALOG], "catalog-1.rwcatalog")
        recovered = pub.recover(release, release.assets(), work)
        self.assertEqual(assets[pub.CATALOG], recovered[pub.CATALOG])
        pub.promote(*self.prepare("publish"))
        self.assertEqual((2, 5), self.current()[:2])

    def test_stale_writer_cannot_replace_newer_feed(self):
        args = self.prepare("publish")
        self.release.rename(args[1][pub.CATALOG], "moved")
        self.release.upload(self.initial / pub.CATALOG, "concurrent")
        with self.assertRaisesRegex(ValueError, "Feed changed"):
            pub.promote(*args)
        self.assertEqual((1, 4, ""), self.current())

    def test_untrusted_feed_never_reaches_signing(self):
        data = json.loads(self.release.download(pub.CATALOG))
        data["Revision"] += 1
        self.release.files[pub.CATALOG] = (99, json.dumps(data).encode(), "")
        with self.assertRaises(subprocess.CalledProcessError):
            self.prepare("publish")
        self.assertEqual([], self.release.operations)


if __name__ == "__main__":
    unittest.main()
