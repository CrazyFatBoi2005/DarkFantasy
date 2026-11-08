import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
SCRIPT=Path(__file__).resolve().parents[1]/'studio.py'
spec=importlib.util.spec_from_file_location('studio',SCRIPT);studio=importlib.util.module_from_spec(spec);spec.loader.exec_module(studio)
class PacketTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.root=Path(self.temp.name)/'packet';self.run_cmd('init');self.data=studio.load(self.root)
        self.data['tasks']=[dict(id='model',owner='artist',status='done',required_revision=1,deps=[],inputs=[],outputs=['mesh'],owned_files=['a']),dict(id='fx',owner='vfx',status='queued',required_revision=1,deps=['model'],inputs=[dict(id='mesh',version=1)],outputs=[],owned_files=['b'])]
        p=self.root/'artifacts'/'mesh.txt';p.write_text('spec only')
        self.data['artifacts']=[dict(id='mesh',version=1,producer='model',requirements_revision=1,path='artifacts/mesh.txt',sha256=hashlib.sha256(p.read_bytes()).hexdigest(),kind='spec',status='current')]
        studio.save(self.root,self.data)
    def tearDown(self):self.temp.cleanup()
    def run_cmd(self,*args):return subprocess.run([sys.executable,str(SCRIPT),args[0],str(self.root),*args[1:]],capture_output=True,text=True)
    def test_valid_packet(self):self.assertEqual([],studio.validate(self.root,self.data))
    def test_preserves_existing_packet(self):self.assertNotEqual(0,self.run_cmd('init').returncode);self.assertEqual(self.data,studio.load(self.root))
    def test_revision_invalidates_dependents(self):
        self.assertEqual(0,self.run_cmd('revise','--tasks','model','--reason','dimensions changed').returncode)
        d=studio.load(self.root);self.assertEqual(2,d['brief_revision']);self.assertTrue(all(t['status']=='stale' for t in d['tasks']));self.assertEqual('stale',d['artifacts'][0]['status'])
    def test_unaffected_task_keeps_revision(self):
        self.data['tasks'].append(dict(id='route',owner='ld',status='queued',required_revision=1,deps=[],inputs=[],outputs=[],owned_files=['route']))
        studio.save(self.root,self.data);self.run_cmd('revise','--tasks','model','--reason','only appearance')
        route=studio.load(self.root)['tasks'][2];self.assertEqual('queued',route['status']);self.assertEqual(1,route['required_revision'])
    def test_unknown_revision_is_noop(self):self.assertNotEqual(0,self.run_cmd('revise','--tasks','absent','--reason','x').returncode);self.assertEqual(self.data,studio.load(self.root))
    def test_cycle_rejected(self):self.data['tasks'][0]['deps']=['fx'];self.assertTrue(any('cycle' in e for e in studio.validate(self.root,self.data)))
    def test_hash_change_rejected(self):(self.root/'artifacts/mesh.txt').write_text('changed');self.assertTrue(any('hash' in e for e in studio.validate(self.root,self.data)))
    def test_stale_input_rejected(self):self.data['tasks'][1]['status']='running';self.data['tasks'][1]['inputs'][0]['version']=2;self.assertTrue(any('input' in e for e in studio.validate(self.root,self.data)))
    def test_done_incompatible_revision(self):self.data['artifacts'][0]['requirements_revision']=2;self.assertTrue(any('output' in e for e in studio.validate(self.root,self.data)))
    def test_conflicting_lease_rejected(self):
        self.assertEqual(0,self.run_cmd('lease','--app','unity','--owner','artist').returncode)
        self.assertNotEqual(0,self.run_cmd('lease','--app','unity','--owner','vfx').returncode)
        self.assertNotEqual(0,self.run_cmd('release','--app','unity','--owner','vfx').returncode)
        self.assertEqual('artist',studio.load(self.root)['leases']['unity'])
        self.assertEqual(0,self.run_cmd('release','--app','unity','--owner','artist').returncode)
    def test_file_ownership_collision(self):self.data['tasks'][1]['owned_files']=['a'];self.assertTrue(any('owners' in e for e in studio.validate(self.root,self.data)))
    def test_budget_reservation_counts(self):self.data['budget']={'limit':10,'spent':6,'reserved':5};self.assertTrue(any('budget' in e for e in studio.validate(self.root,self.data)))
    def test_active_job_reserve_must_match(self):
        self.data['budget']={'limit':10,'unit':'credits','spent':0,'reserved':0}
        self.data['pending_jobs']=[dict(provider='example',job_id='live-job',task_id='model',status='running',reserved_cost=25,unit='credits',requirements_revision=1,last_checked='2026-11-08T17:00:00+05:00')]
        self.assertTrue(any('reserved differs' in e for e in studio.validate(self.root,self.data)))
    def test_negative_or_nonfinite_amounts_rejected(self):
        for value in [-100,float('nan'),float('inf')]:
            self.data['budget']={'limit':10,'spent':value,'reserved':0}
            self.assertTrue(any('nonnegative' in e for e in studio.validate(self.root,self.data)))
    def test_valid_pending_job(self):
        self.data['budget']={'limit':30,'unit':'credits','spent':0,'reserved':25}
        self.data['pending_jobs']=[dict(provider='example',job_id='live-job',task_id='model',status='running',reserved_cost=25,unit='credits',requirements_revision=1,last_checked='2026-11-08T17:00:00+05:00')]
        self.assertEqual([],studio.validate(self.root,self.data))
    def test_unknown_job_cost_requires_reconciliation(self):
        self.data['budget']={'limit':None,'unit':'credits','spent':0,'reserved':0}
        self.data['pending_jobs']=[dict(provider='example',job_id='live-job',task_id='model',status='unknown',reserved_cost=None,unit='credits',requirements_revision=1,last_checked='2026-11-08T17:00:00+05:00')]
        self.assertTrue(any('unresolved' in e for e in studio.validate(self.root,self.data)))
    def test_artifact_escape_rejected(self):self.data['artifacts'][0]['path']='../outside';self.assertTrue(any('escapes' in e for e in studio.validate(self.root,self.data)))
if __name__=='__main__':unittest.main()
