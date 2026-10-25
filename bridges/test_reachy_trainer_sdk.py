"""Actual pinned Reachy protobuf batch-command contract; no robot/network."""
import unittest
from unittest.mock import Mock
from reachy_trainer import TrainerRpcClient


class ActualSdk(unittest.TestCase):
    def setUp(self):
        from reachy_sdk_api import joint_pb2
        from google.protobuf import wrappers_pb2
        self.client=TrainerRpcClient.__new__(TrainerRpcClient)
        self.client.pb=joint_pb2;self.client.wrappers=wrappers_pb2
        self.client.stub=Mock();self.client.stub.SendJointsCommands.return_value.success=True
        self.targets={'l_elbow_pitch':-.1,'r_elbow_pitch':-.12}
        self.calibration={n:{'rate':.02} for n in self.targets}
    def test_batch_positions_rates_and_no_unrequested_compliance(self):
        self.client.command_pose(self.targets,self.calibration)
        request=self.client.stub.SendJointsCommands.call_args.args[0]
        self.assertEqual(len(request.commands),2)
        for c in request.commands:
            self.assertAlmostEqual(c.goal_position.value,self.targets[c.id.name])
            self.assertAlmostEqual(c.speed_limit.value,.02)
            self.assertFalse(c.HasField('compliant'))
        self.assertEqual(self.client.stub.SendJointsCommands.call_args.kwargs['timeout'],1.)
    def test_explicit_prepared_stiffness_sets_false_with_current_goals(self):
        self.client.command_pose(self.targets,self.calibration,True)
        request=self.client.stub.SendJointsCommands.call_args.args[0]
        for c in request.commands:self.assertTrue(c.HasField('compliant'));self.assertFalse(c.compliant.value)
    def test_ambiguous_rejection_is_not_retried(self):
        self.client.stub.SendJointsCommands.return_value.success=False
        with self.assertRaises(Exception):self.client.command_pose(self.targets,self.calibration)
        self.assertEqual(self.client.stub.SendJointsCommands.call_count,1)


if __name__=='__main__':unittest.main()
