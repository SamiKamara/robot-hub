"""Read-only Ethernet priority/identity/route tests; all network calls injected."""
import threading
import time
import socket
import struct
import unittest
from unittest.mock import Mock,patch
from wired_discovery import (candidates, select, reachy_mdns_peers, Selection, CheckedClient,
                             NetworkSelectionError, REACHY_MDNS_QUESTION)
from reachy_bridge import ReachyBridge
from reachy_tests import Clock, FakeClient, valid_profile


def plan(address='169.254.42.2',mask='255.255.0.0',override=''):
    return {'ethernet_first':True,'ethernet_host':override,'interfaces':[
        {'address':address,'mask':mask,'index':3,'neighbours':[]}]}


class Discovery(unittest.TestCase):
    def pick(self,robot='reachy',options=None,probe=None,**kwargs):
        return select(robot,'192.168.1.118:50055' if robot=='reachy' else '192.168.80.3',options or plan(),
            probe or (lambda host,port:True),route=lambda h,p:('10.0.0.2' if robot=='spot' else '169.254.42.2'),
            tcp=lambda *args:True,**kwargs)
    def test_reachy_link_local_hint_is_primary_without_sweeping_slash16(self):
        items=candidates('reachy','192.168.1.118:50055',plan())
        self.assertEqual(items,[('169.254.42.1',50055,'169.254.42.2'),('169.254.42.1',3972,'169.254.42.2')])
        result=self.pick();self.assertEqual(result.endpoint,'169.254.42.1:50055')
    def test_prepared_reachy_address_gets_four_seconds_for_arp_resolution(self):
        options = plan()
        options['interfaces'][0]['neighbours'] = ['169.254.42.3']
        probe = Mock(return_value=True)
        with patch('wired_discovery.tcp_open', side_effect=lambda h, p, s, timeout: timeout > .2) as tcp:
            result = select('reachy', 'saved', options, probe, route=lambda *_: '169.254.42.2')
        self.assertEqual(result.endpoint, '169.254.42.1:50055')
        self.assertEqual({(call.args[0], call.args[3]) for call in tcp.call_args_list},
                         {('169.254.42.1', 4.0), ('169.254.42.3', .2)})

    def test_reachy_name_reply_is_only_a_same_subnet_hint_and_respects_override(self):
        resolver = Mock(return_value={'169.254.42.2': ['169.254.42.7', '192.168.1.23', '169.254.42.2']})
        probe = Mock(side_effect=lambda host, _: host == '169.254.42.7')
        result = self.pick(resolve=resolver, probe=probe)
        self.assertEqual(result.endpoint, '169.254.42.7:50055')
        self.assertEqual({call.args[0] for call in probe.call_args_list}, {'169.254.42.1', '169.254.42.7'})
        resolver.reset_mock()
        result = self.pick(options=plan(override='169.254.42.5'), resolve=resolver)
        self.assertEqual(result.endpoint, '169.254.42.5:50055')
        resolver.assert_not_called()

    def test_reachy_name_query_is_bound_and_only_accepts_matching_replies(self):
        socket_context = Mock()
        peer = Mock()
        socket_context.__enter__ = Mock(return_value=peer)
        socket_context.__exit__ = Mock()
        event = Mock(fileobj=peer, data='169.254.42.2')
        ready = Mock()
        ready.__enter__ = Mock(return_value=ready)
        ready.__exit__ = Mock()
        ready.get_map.side_effect = [True, True, True, False]
        ready.select.return_value = [(event, 1)]
        answer = struct.pack('!6H', 23, 0x8400, 1, 1, 0, 0) + REACHY_MDNS_QUESTION + b'\xc0\x0c\x00\x01\x00\x01\x00\x00\x00\x0a\x00\x04\xa9\xfe\x2a\x07'
        peer.recvfrom.side_effect = [(answer, ('169.254.42.8', 53)),
                                     (b'\x00\x00' + answer[2:], ('169.254.42.9', 5353)),
                                     (answer, ('169.254.42.7', 5353))]
        with patch('wired_discovery.socket.socket', return_value=socket_context), \
                patch('wired_discovery.selectors.SelectSelector', return_value=ready), \
                patch('wired_discovery.secrets.randbits', return_value=23):
            self.assertEqual(reachy_mdns_peers(plan()['interfaces'], threading.Event(), .5),
                             {'169.254.42.2': ['169.254.42.7']})
        peer.bind.assert_called_once_with(('169.254.42.2', 0))
        peer.setsockopt.assert_called_once_with(socket.IPPROTO_IP, socket.IP_MULTICAST_IF, socket.inet_aton('169.254.42.2'))
        peer.sendto.assert_called_once_with(struct.pack('!6H', 23, 0, 1, 0, 0, 0) + REACHY_MDNS_QUESTION,
                                            ('224.0.0.251', 5353))
    def test_spot_direct_hint_and_custom_endpoint(self):
        result=self.pick('spot',plan('10.0.0.2','255.255.255.0'),probe=lambda h,p:h=='10.0.0.3')
        self.assertEqual(result.endpoint,'10.0.0.3');self.assertEqual(result.source,'10.0.0.2')
        result=self.pick('spot',plan('10.0.0.2','255.255.255.0','10.0.0.45'))
        self.assertEqual(result.endpoint,'10.0.0.45')
    def test_disabled_or_no_cable_does_not_probe_and_keeps_saved_endpoint(self):
        for options in (None,{}, {'ethernet_first':False}, {'ethernet_first':True,'interfaces':[]}):
            probe=Mock(side_effect=AssertionError('must not probe'));events=[]
            result=select('spot','saved-host',options,probe,notify=lambda code,ep='':events.append(code))
            self.assertEqual(result.endpoint,'saved-host');probe.assert_not_called()
            self.assertEqual(result.source,'')
    def test_wrong_route_never_probes_even_when_wifi_reaches_host(self):
        probe=Mock();events=[]
        result=select('reachy','saved',plan(),probe,route=lambda *args:'192.168.1.10',tcp=lambda *args:True,
            notify=lambda code,ep='':events.append(code))
        probe.assert_not_called();self.assertEqual(result.endpoint,'saved');self.assertIn('EthernetUnavailable',events)
    def test_tcp_only_or_wrong_robot_is_not_selected(self):
        result=self.pick(probe=lambda *args:False)
        self.assertEqual(result.endpoint,'192.168.1.118:50055');self.assertFalse(result.source)
    def test_neighbours_and_small_subnets_are_bounded_filtered_and_deduplicated(self):
        options=plan('10.1.1.2','255.255.255.0')
        options['interfaces'][0]['neighbours']=['10.1.1.5','10.1.1.5','8.8.8.8','10.1.1.2','10.1.1.255']
        items=candidates('spot','elsewhere',options)
        self.assertEqual(len(items),253);self.assertEqual(len(set(items)),253)
        self.assertNotIn(('8.8.8.8',443,'10.1.1.2'),items)
        self.assertNotIn(('10.1.1.2',443,'10.1.1.2'),items)
    def test_multiple_matching_robots_block_without_fallback(self):
        with self.assertRaises(NetworkSelectionError):
            self.pick('spot',plan('10.0.0.2','255.255.255.0'),probe=lambda h,p:h in ('10.0.0.3','10.0.0.4'))
    def test_override_avoids_ambiguity_and_does_not_scan_other_hosts(self):
        options=plan('169.254.42.2','255.255.0.0','169.254.42.9:4999')
        self.assertEqual(candidates('reachy','saved',options),[('169.254.42.9',4999,'169.254.42.2')])
        self.assertEqual(self.pick(options=options).endpoint,'169.254.42.9:4999')
    def test_off_subnet_override_does_not_send_or_change_ip_settings(self):
        options=plan(override='10.0.0.3:50055');probe=Mock()
        result=self.pick(options=options,probe=probe)
        probe.assert_not_called();self.assertFalse(result.source)
    def test_cancel_before_or_during_search_does_not_connect(self):
        stop=threading.Event();stop.set();probe=Mock()
        with self.assertRaises(NetworkSelectionError):self.pick(stop=stop,probe=probe)
        probe.assert_not_called()
        stop.clear()
        def cancel(*args):stop.set();return True
        with self.assertRaises(NetworkSelectionError):self.pick(stop=stop,probe=cancel)
    def test_search_deadline_never_picks_first_racing_robot(self):
        def slow(*args):time.sleep(.04);return True
        with self.assertRaises(NetworkSelectionError):self.pick(probe=slow,budget=.01)
        time.sleep(.05)
    def test_route_change_after_public_probe_refuses_selection(self):
        calls={}
        def route(h,p):calls[(h,p)]=calls.get((h,p),0)+1;return '169.254.42.2' if calls[(h,p)]==1 else '192.168.1.10'
        result=select('reachy','saved',plan(),lambda *args:True,route=route,tcp=lambda *args:True)
        self.assertEqual(result.endpoint,'saved')
    def test_selected_route_is_guarded_and_never_switches_to_wifi(self):
        route=Mock(return_value='10.0.0.2');selection=Selection('10.0.0.3','10.0.0.2',443,route)
        selection.ensure();route.return_value='192.168.80.2'
        with self.assertRaises(NetworkSelectionError):selection.ensure()
    def test_reachy_guard_blocks_commands_but_allows_local_close(self):
        route=Mock(return_value='169.254.42.2');client=Mock();selection=Selection('169.254.42.1:50055','169.254.42.2',50055,route)
        guarded=CheckedClient(client,selection);guarded.read();client.read.assert_called_once()
        route.return_value='192.168.1.2'
        for name in ('read','discover','command','command_pose'):
            with self.assertRaises(NetworkSelectionError):getattr(guarded,name)()
        client.command.assert_not_called();guarded.close();client.close.assert_called_once()
    def test_errors_do_not_reflect_arbitrary_probe_payloads(self):
        def private(*args):raise RuntimeError('private secret SDK detail')
        result=self.pick(probe=private);self.assertNotIn('private',str(result))
    def test_malformed_or_public_network_inputs_cannot_expand_discovery(self):
        for endpoint in ('127.0.0.1:1','8.8.8.8:99','::1','not a host;command'):
            options=plan(override=endpoint)
            try:self.assertEqual(candidates('reachy','saved',options),[])
            except NetworkSelectionError:pass
        self.assertEqual(candidates('spot','10.0.0.3',plan('80.221.1.10','255.255.255.0')),[])


class BridgeIntegration(unittest.TestCase):
    def test_reachy_public_identity_requires_reviewed_joint_map(self):
        from reachy_tests import Clock,FakeClient,valid_profile
        from reachy_bridge import ReachyBridge
        clock=Clock();client=FakeClient('unused',clock);bridge=ReachyBridge(lambda _:client,clock=clock,wall=clock)
        bridge.profile=valid_profile()
        self.assertTrue(bridge.ethernet_probe('10.0.0.3',50055))
        bridge.profile['expected_joint_fingerprint']='different'
        self.assertFalse(bridge.ethernet_probe('10.0.0.3',50055));self.assertEqual(client.commands,[])
    def test_reachy_discovery_checks_all_joint_positions_before_selecting(self):
        clock=Clock(); client=FakeClient('unused',clock)
        bridge=ReachyBridge(lambda _:client,clock=clock,wall=clock)
        self.assertTrue(bridge.ethernet_probe('169.254.42.1',50055))
        client.position=float('nan')
        self.assertFalse(bridge.ethernet_probe('169.254.42.1',50055))
        client.position=0
        client.names['l_elbow_pitch']=8
        self.assertFalse(bridge.ethernet_probe('169.254.42.1',50055))
        self.assertTrue(client.closed)
        self.assertFalse(client.commands)
    def test_reachy_retries_with_new_ipv4_inventory_until_positions_are_ready(self):
        clock=Clock(); bridge=ReachyBridge(clock=clock)
        bridge.generation='1'*32
        no_address=dict(plan(),physical_link=True,interfaces=[])
        def wait_for_address(delay):
            clock.advance(delay)
            bridge.network_update=(bridge.generation,plan())
        chosen=Selection('169.254.42.1:50055','169.254.42.2',50055)
        with patch.object(bridge.stop_pending,'wait',side_effect=wait_for_address), \
                patch('reachy_bridge.select',side_effect=[Selection('saved'),Selection('saved'),chosen]) as search:
            self.assertEqual(bridge.select_network('saved',no_address),chosen)
        self.assertEqual([call.args[2] for call in search.call_args_list],[no_address,plan(),plan()])
        self.assertEqual([event['result'] for event in bridge.take_network_events()],
                         ['CheckingEthernet','WaitingForReachyEthernet'])
    def test_reachy_boot_wait_is_bounded_and_honors_stop(self):
        clock=Clock(); bridge=ReachyBridge(clock=clock)
        with patch.object(bridge.stop_pending,'wait',side_effect=clock.advance), \
                patch('reachy_bridge.select',return_value=Selection('saved')):
            self.assertEqual(bridge.select_network('saved',plan()),Selection('saved'))
        self.assertGreater(clock.now,1100)
        self.assertLessEqual(clock.now,1120)
        self.assertEqual(bridge.take_network_events()[-1]['result'],'EthernetUnavailable')
        def cancel(delay):
            bridge.stop_pending.set()
        with patch.object(bridge.stop_pending,'wait',side_effect=cancel), \
                patch('reachy_bridge.select',return_value=Selection('saved')) as search:
            with self.assertRaisesRegex(NetworkSelectionError,'cancelled by STOP'):
                bridge.select_network('saved',plan())
        search.assert_called_once()
    def test_reachy_explicit_ethernet_waits_for_a_late_cable_and_retains_the_target(self):
        clock = Clock()
        bridge = ReachyBridge(clock=clock)
        bridge.generation = '1' * 32
        no_cable = dict(plan(override='169.254.42.1:50055'), physical_link=False, interfaces=[])
        chosen = Selection('169.254.42.1:50055', '169.254.42.2', 50055)

        def cable_appears(delay):
            clock.advance(delay)
            bridge.network_update = (bridge.generation, plan())

        with patch.object(bridge.stop_pending, 'wait', side_effect=cable_appears), \
                patch('reachy_bridge.select', side_effect=[Selection('saved'), chosen]) as search:
            self.assertEqual(bridge.select_network('saved', no_cable), chosen)
        self.assertEqual(search.call_args.args[2]['ethernet_host'], no_cable['ethernet_host'])

    def test_reachy_explicit_ethernet_timeout_never_opens_the_fallback(self):
        clock = Clock()
        factory = Mock()
        bridge = ReachyBridge(factory, clock=clock)
        msg = dict(protocol=1, op='connect', generation='1' * 32, robot='reachy',
                   application='personal-trainer', instance='synthetic', host='saved:50055',
                   network=dict(plan(override='169.254.42.1:50055'), physical_link=False, interfaces=[]))
        with patch.object(bridge.stop_pending, 'wait', side_effect=clock.advance):
            rows = bridge.process(msg)
        factory.assert_not_called()
        self.assertIn('ReachyWiredUnavailable', [row['result'] for row in rows])
        self.assertEqual(rows[-1]['kind'], 'error')
        stop = bridge.process(dict(protocol=1, op='stop', generation=msg['generation'], request='stop'))
        release = bridge.process(dict(protocol=1, op='release', generation=msg['generation'], request='release'))
        self.assertEqual(stop[0]['result'], 'ReadOnlyClosed')
        self.assertEqual(release[0]['kind'], 'released')

    def test_reachy_selected_endpoint_is_used_and_saved_host_is_not_overwritten(self):
        from reachy_tests import Clock,FakeClient,valid_profile
        from reachy_bridge import ReachyBridge
        clock=Clock();clients=[];hosts=[]
        def factory(host):hosts.append(host);client=FakeClient('unused',clock);clients.append(client);return client
        bridge=ReachyBridge(factory,clock=clock,wall=clock)
        chosen=Selection('169.254.42.1:50055','169.254.42.2',50055,lambda *args:'169.254.42.2')
        msg=dict(protocol=1,op='connect',generation='1'*32,robot='reachy',application='personal-trainer',instance='synthetic',host='saved:50055',profile=valid_profile(),network=plan())
        with patch('reachy_bridge.select',return_value=chosen):rows=bridge.process(msg)
        self.assertEqual(hosts,['169.254.42.1:50055']);self.assertEqual(msg['host'],'saved:50055')
        selected=next(row for row in rows if row['result']=='EthernetSelected')
        self.assertEqual((selected['network_endpoint'],selected['network_source']),(chosen.endpoint,chosen.source))
        self.assertEqual(rows[-1]['kind'],'state');self.assertEqual(clients[0].commands,[])
    def test_reachy_rejects_identity_change_after_wired_selection(self):
        clock=Clock(); client=FakeClient('unused',clock); client.generation=2021
        bridge=ReachyBridge(lambda _:client,clock=clock,wall=clock)
        chosen=Selection('169.254.42.1:50055','169.254.42.2',50055,lambda *args:'169.254.42.2')
        msg=dict(protocol=1,op='connect',generation='1'*32,robot='reachy',application='personal-trainer',instance='synthetic',host='saved:50055',profile=valid_profile(),network=plan())
        with patch('reachy_bridge.select',return_value=chosen):
            rows=bridge.process(msg)
        self.assertEqual(rows[-1]['kind'],'error')
        self.assertNotIn('EthernetSelected',[event['result'] for event in rows])
        self.assertFalse(client.commands)
    def test_reachy_prebound_stop_cancels_discovery_and_no_client_starts(self):
        from reachy_bridge import ReachyBridge
        factory=Mock();bridge=ReachyBridge(factory);bridge.notice_stop({'generation':'1'*32})
        msg=dict(protocol=1,op='connect',generation='1'*32,robot='reachy',application='personal-trainer',instance='synthetic',host='saved:50055',profile={},network=plan())
        rows=bridge.process(msg);factory.assert_not_called();self.assertEqual(rows[-1]['result'],'Failed')
    def test_spot_discovery_uses_public_identity_before_authentication(self):
        from spot_bridge import SpotBridge
        from test_spot_bridge import FakeSDK,reviewed_profile
        sdk=FakeSDK();sdk.ethernet_probe=Mock(return_value=True)
        bridge=SpotBridge(lambda:sdk)
        selected=Selection('10.0.0.3','10.0.0.2',443,lambda *args:'10.0.0.2')
        def choose(robot,saved,options,probe,**kwargs):
            self.assertEqual(sdk.calls,[]);self.assertTrue(probe('10.0.0.3',443));return selected
        msg=dict(protocol=1,op='connect',generation='1'*32,robot='spot',application='exercise-trainer',instance='synthetic',host='saved-host',username='synthetic',password='synthetic',profile=reviewed_profile(),network=plan('10.0.0.2','255.255.255.0'))
        with patch('spot_bridge.select',side_effect=choose):rows=bridge.handle(msg)
        self.assertEqual(rows[-1]['kind'],'state');self.assertIsNotNone(sdk.network_guard)
        self.assertNotIn('acquire',sdk.calls);self.assertNotIn('power_on',sdk.calls)
    def test_spot_actual_public_id_probe_never_authenticates(self):
        from spot_bridge import SpotSDK
        from test_spot_bridge import reviewed_profile
        from types import SimpleNamespace
        robot=Mock();robot.ensure_client.return_value.get_id.return_value.serial_number='SYNTHETIC-SERIAL'
        robot.__exit__=Mock()
        with patch('bosdyn.client.create_standard_sdk',return_value=Mock(create_robot=Mock(return_value=robot))):
            self.assertTrue(SpotSDK.ethernet_probe('10.0.0.3',443,SimpleNamespace(**reviewed_profile())))
        robot.authenticate.assert_not_called();robot.ensure_client.return_value.get_id.assert_called_once_with(timeout=.75)


if __name__=='__main__':unittest.main()
