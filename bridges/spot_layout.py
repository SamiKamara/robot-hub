"""Fixed session axes with explicit native-fixed or observed-space station policy.

Observed mode requires known cells and plans local corridors. Native-fixed mode
sets LEFT/RIGHT at 0.40 m without querying grids and delegates walking feasibility
to Spot's own avoidance. Both retain fixed axes and a geometric envelope; body
routines retain their separate observed clearance. No coordinate comes from a model.
"""
import heapq
import math
from trainer_profile import ProfileError, finite


class Layout:
    def __init__(self, pose, policy):
        self.center = tuple(pose)
        self.policy = policy
        self.native_fixed = policy.get('mode','observed') == 'native_fixed_40cm'
        if policy.get('mode','observed') not in ('observed','native_fixed_40cm'):
            raise ProfileError('Unknown station policy.')
        self.default_pace = policy.get('default_pace', 'slow')
        if self.default_pace not in ('slow', 'normal'):
            raise ProfileError('Default walking pace must be slow or normal.')
        for key in ('radius', 'half_width', 'half_depth', 'minimum_leg', 'preferred_leg', 'step', 'arrival', 'heading_tolerance', 'max_speed', 'slow_speed', 'body_clearance'):
            if not finite(policy.get(key)) or policy[key] <= 0:
                raise ProfileError('Review positive station search, footprint, pace and arrival limits.')
        if not (.05 <= policy['step'] <= .25 and policy['arrival'] < policy['minimum_leg']/2 and
                policy['minimum_leg'] <= policy['preferred_leg'] <= policy['half_width'] and
                policy['radius'] < min(policy['half_depth'], policy['half_width']) and
                policy['slow_speed'] <= policy['max_speed'] <= .5):
            raise ProfileError('Station policy does not define a bounded usable envelope.')
        if self.native_fixed and (policy['minimum_leg'] != .4 or policy['preferred_leg'] != .4 or
                                  policy['max_speed'] > .15 or policy['arrival'] > .06):
            raise ProfileError('Native fixed stations require 0.40 m sides, speed at most 0.15 m/s and arrival at most 0.06 m.')
        self.revision = 1
        self.stations = {'CENTER': (0., 0.)}

    def world(self, p):
        x, y, h = self.center
        return (x + math.cos(h)*p[0]-math.sin(h)*p[1], y+math.sin(h)*p[0]+math.cos(h)*p[1])

    def local(self, pose):
        dx, dy = pose[0]-self.center[0], pose[1]-self.center[1]
        c, s = math.cos(self.center[2]), math.sin(self.center[2])
        return (c*dx+s*dy, -s*dx+c*dy)

    def inside(self, p):
        # Keep the complete circumscribed footprint inside the envelope.
        return abs(p[0])+self.policy['radius'] <= self.policy['half_depth'] and abs(p[1])+self.policy['radius'] <= self.policy['half_width']

    def free(self, p, observed, body=False):
        if not self.inside(p):
            return False
        if self.native_fixed and not body:
            return True  # Geometric envelope only; native avoidance owns walk feasibility.
        return callable(observed) and observed(*self.world(p), max(self.policy['radius'], self.policy['body_clearance'] if body else 0))

    def segment(self, start, end, observed):
        distance = math.dist(start, end)
        n = max(1, math.ceil(distance/(self.policy['step']/2)))
        return all(self.free((start[0]+(end[0]-start[0])*i/n, start[1]+(end[1]-start[1])*i/n), observed) for i in range(n+1))

    def route(self, start, goal, observed):
        if self.native_fixed:
            return [goal] if self.inside(start) and self.inside(goal) else None
        if not self.free(start, observed) or not self.free(goal, observed):
            return None
        if self.segment(start, goal, observed):
            return [goal]
        step = self.policy['step']
        key = lambda p: (round(p[0]/step), round(p[1]/step))
        a, b = key(start), key(goal)
        frontier, costs, parents = [(0, a)], {a: 0}, {a: None}
        found = None
        while frontier and len(parents) < 4096:
            _, node = heapq.heappop(frontier)
            p = (node[0]*step, node[1]*step)
            if node == a and not self.segment(start, p, observed):
                return None
            if math.dist(p, goal) <= step*1.5 and self.segment(p, goal, observed):
                found = node
                break
            for dx, dy in ((1,0),(-1,0),(0,1),(0,-1)):
                other = (node[0]+dx,node[1]+dy)
                q = (other[0]*step,other[1]*step)
                cost = costs[node]+step
                if (other not in costs or cost < costs[other]) and self.segment(p,q,observed):
                    parents[other], costs[other] = node, cost
                    heapq.heappush(frontier,(cost+math.dist(q,goal),other))
        if found is None:
            return None
        points = [goal]
        while found is not None:
            points.append((found[0]*step,found[1]*step)); found=parents[found]
        points.reverse()
        # Simplify only over freshly checked corridors.
        result, current = [], start
        while points:
            index = next((i for i in range(len(points)-1,-1,-1) if self.segment(current,points[i],observed)),None)
            if index is None:
                return None
            current=points[index]; result.append(current); points=points[index+1:]
        return result

    def resolve(self, observed):
        if self.native_fixed:
            resolved={'CENTER':(0.,0.),'LEFT':(0.,.4),'RIGHT':(0.,-.4)}
            if not all(self.inside(p) for p in resolved.values()):
                raise ProfileError('Fixed 40 cm stations do not fit the reviewed envelope.')
            if resolved != self.stations:
                self.revision+=1;self.stations=resolved
            return resolved
        if not self.free((0,0),observed,True):
            detail=getattr(observed,'reason','')
            raise ProfileError('Fixed CENTER is blocked, unobserved or lacks body-routine clearance.'+
                               (' '+detail if isinstance(detail,str) else ''))
        resolved = {'CENTER': (0.,0.)}
        p=self.policy
        for label, sign in (('LEFT',1),('RIGHT',-1)):
            old=self.stations.get(label)
            if old and self.route((0,0),old,observed):
                resolved[label]=old; continue
            candidates=[]
            distance=p['preferred_leg']
            while distance+1e-6 >= p['minimum_leg']:
                for offset in (0., p['step'], -p['step'], p['step']*2, -p['step']*2):
                    candidates.append((offset,sign*distance))
                distance-=p['step']
            candidate=next((v for v in candidates if self.route((0,0),v,observed)),None)
            if candidate is None:
                detail=getattr(observed,'reason','')
                raise ProfileError('No feasible observed endpoint/corridor for '+label+'. Walking is held.'+
                                   (' '+detail if isinstance(detail,str) else ''))
            resolved[label]=candidate
        if resolved != self.stations:
            self.revision+=1; self.stations=resolved
        return resolved
