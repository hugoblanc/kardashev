"""Bibliothèque des clips des personnages squelettés : clips CC0 de Quaternius et clips composés par script.

Un clip du jeu porte un nom standard que le client lit sans code propre au rôle (RigModel.cs) :

| Nom | Joué quand | Source |
| --- | --- | --- |
| idle | à l'arrêt, sans travail | Idle_Loop (ou composé : fusil en travers) |
| walk | déplacement lent (bousculade, mise en formation) | Walk_Loop |
| run | déplacement normal | Jog_Fwd_Loop |
| carry | déplacement avec une charge | composé : course, bras qui tiennent la charge devant la poitrine |
| chop, mine, farm, build | récolte du bois, du minerai, de la ferme ; chantier | TreeChopping_Loop, composé (pioche), Farm_Harvest, Fixing_Kneeling |
| aim, fire, reload | combat au fusil | composés : épaulé, recul, rechargement |
| heal | soin | composé : mains vers le blessé |
| protest | grève | composé : pancarte brandie |
| talk, point | génie | Idle_Talking_Loop, composé : bras tendu |
| drive | conducteur | Driving_Loop |
| death_once | mort, jouée une fois | Death01 |

Un clip composé part d'un clip source (le corps, les jambes, le poids) et remplace par cinématique inverse ce que
tiennent les mains, image par image ; le résultat est cuit en clés comme un clip ordinaire. Les fonctions de
composition reçoivent un Rig et la phase t (0 à 1) ; elles travaillent dans l'espace du squelette, en mètres du
mannequin (le personnage regarde -Y, Z vers le haut, +X à sa gauche). Les mesures qu'on leur passe (outil, fusil) sont
en unités du jeu, comme les pièces des scripts de modèles : Rig.u les convertit.
"""

import math

import bpy
from mathutils import Matrix, Vector

FPS = 24
# Foulée de la course et de la marche (unités du jeu par seconde à 1x) : le client la connaît (RigModel.RunStride,
# WalkStride) pour faire tourner les jambes sans glisser. Humanoid.assemble() vérifie qu'un personnage la respecte.
RUN_STRIDE, WALK_STRIDE = 0.840, 0.315


class Clip:
    """Un clip du jeu : un clip source tel quel, ou composé par fn(rig, t) sur ce clip source.

    seconds : durée du clip composé (par défaut celle de la source) ; rate : vitesse de lecture de la source
    pendant la composition (2 joue la source deux fois plus vite).
    """

    def __init__(self, base, fn=None, seconds=None, rate=1.0):
        self.base, self.fn, self.seconds, self.rate = base, fn, seconds, rate


def smooth(a, b, t):
    """Montée douce de 0 à 1 entre a et b."""
    x = max(0.0, min(1.0, (t - a) / (b - a)))
    return x * x * (3 - 2 * x)


def lerp(a, b, x):
    return a + (b - a) * x


class Frame:
    """Repère orthonormé : origine, avant, haut, droite du personnage (espace du squelette)."""

    def __init__(self, origin, fwd, up):
        self.o = origin.copy()
        self.fwd = fwd.normalized()
        self.up = (up - self.fwd * up.dot(self.fwd)).normalized()
        self.right = self.fwd.cross(self.up)  # -Y vers l'avant, Z en haut : la droite est -X

    def p(self, fwd=0.0, up=0.0, right=0.0):
        return self.o + self.fwd * fwd + self.up * up + self.right * right

    def d(self, fwd=0.0, up=0.0, right=0.0):
        return (self.fwd * fwd + self.up * up + self.right * right).normalized()


class Rig:
    """Ce que voit une fonction de composition : positions des os posés, repères, et les gestes de base."""

    def __init__(self, k):
        self.k = k
        self.arm = k.armature
        self.u = 1.0 / k.armature.scale.x  # unités du jeu vers mètres du mannequin
        self.fists = {s: (lo + hi) / 2 for s, (lo, hi) in k.hands.items()}

    def _update(self):
        bpy.context.view_layer.update()

    def pb(self, bone):
        return self.arm.pose.bones[bone]

    def pos(self, bone, tail=False):
        b = self.pb(bone)
        return (b.tail if tail else b.head).copy()

    def chest(self):
        """Repère du haut du buste (suit le balancement du clip source) : origine entre les épaules."""
        m = self.pb("spine_03").matrix
        mid = (self.pos("upperarm_l") + self.pos("upperarm_r")) / 2
        return Frame(mid, m.col[2].xyz, m.col[1].xyz)

    def body(self):
        """Repère fixe du personnage : origine au sol, sous le bassin."""
        return Frame(Vector((0, 0, 0)), Vector((0, -1, 0)), Vector((0, 0, 1)))

    def shoulder(self, side):
        return self.pos("upperarm_" + side)

    def bend(self, bone, axis, degrees):
        """Tourne un os autour d'un axe de l'espace du squelette, par sa base (le buste qui se penche)."""
        b = self.pb(bone)
        head = b.head.copy()
        r = Matrix.Rotation(math.radians(degrees), 4, Vector(axis))
        b.matrix = Matrix.Translation(head) @ r @ Matrix.Translation(-head) @ b.matrix
        self._update()

    def lean(self, degrees, twist=0.0):
        """Penche le buste vers l'avant (degrés, négatif : en arrière) et le tourne vers la droite (twist)."""
        for bone, share in (("spine_01", 0.3), ("spine_02", 0.35), ("spine_03", 0.35)):
            if degrees:
                self.bend(bone, (1, 0, 0), degrees * share)
            if twist:
                self.bend(bone, (0, 0, 1), twist * share)

    def _aim(self, bone, target):
        b = self.pb(bone)
        head = b.head.copy()
        q = b.matrix.col[1].xyz.normalized().rotation_difference((target - head).normalized())
        b.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ b.matrix
        self._update()

    def reach(self, side, wrist, pole):
        """Cinématique inverse à deux os : le poignet vers wrist, le coude du côté de pole (une direction)."""
        bones = self.arm.data.bones
        l1, l2 = bones["upperarm_" + side].length, bones["lowerarm_" + side].length
        s = self.shoulder(side)
        d = wrist - s
        dist = max(abs(l1 - l2) + 1e-3, min(l1 + l2 - 1e-3, d.length))
        n = d.normalized()
        a = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist)
        h = math.sqrt(max(0.0, l1 * l1 - a * a))
        pole = Vector(pole)
        side_dir = pole - n * pole.dot(n)
        if side_dir.length < 1e-5:
            side_dir = Vector((0, 0, -1)) - n * -n.z
        elbow = s + n * a + side_dir.normalized() * h
        self._aim("upperarm_" + side, elbow)
        self._aim("lowerarm_" + side, s + n * dist)

    def grip(self, side, point, handle, out, pole):
        """Pose le poing de ce côté pour que son creux soit en point, le manche qu'il serre selon handle et le dos
        de la main (le prolongement du bras au repos, le côté où frappe un outil) vers out.

        Au repos en T, le manche traverse le poing vers l'avant du personnage (côté pouce) : c'est ainsi que les
        outils sont posés dans les scripts (Humanoid.socket("hand_r")). Le bras suit par cinématique inverse.
        """
        h = Vector(handle).normalized()
        o = Vector(out) - h * Vector(out).dot(h)
        o = o.normalized() if o.length > 1e-5 else h.orthogonal().normalized()
        h0, o0 = Vector((0, -1, 0)), Vector((1 if side == "l" else -1, 0, 0))
        rot = Matrix((h, o, h.cross(o))).transposed() @ Matrix((h0, o0, h0.cross(o0)))
        rest = self.arm.data.bones["hand_" + side].matrix_local
        wrist = point - rot @ (self.fists[side] - rest.translation)
        self.reach(side, wrist, pole)
        hand = self.pb("hand_" + side)
        hand.matrix = Matrix.Translation(self.pos("lowerarm_" + side, tail=True)) @ (rot @ rest.to_3x3()).to_4x4()
        self._update()


# Gestes composés ------------------------------------------------------------------------------------------------


def carry(rig, t):
    """Course chargée : les deux poings tiennent la charge contre la poitrine (elle est liée au buste)."""
    c = rig.chest()
    u = rig.u
    for side, sign in (("r", 1), ("l", -1)):
        p = c.p(fwd=0.13 * u, up=-0.075 * u, right=sign * 0.075 * u)
        rig.grip(side, p, c.up, c.d(fwd=1.0, right=-sign * 0.3), pole=c.d(right=sign, up=-0.6, fwd=-0.3))


def mine(rig, t):
    """Coup de pioche par-dessus la tête, à deux mains, dans le plan de la main droite : levée lente, frappe rapide,
    pointe fichée au sol, dégagement. Le fer de la pioche frappe du côté du dos de la main droite."""
    lift = smooth(0.0, 0.46, t)
    strike = smooth(0.46, 0.6, t) ** 1.6
    back = smooth(0.78, 1.0, t)
    theta = lerp(lerp(-38.0, 122.0, lift), -42.0, strike)
    theta = lerp(theta, -38.0, back)
    rig.lean(lerp(lerp(lerp(8.0, -6.0, lift), 32.0, strike), 8.0, back))
    c = rig.chest()
    u = rig.u
    a = math.radians(theta)
    radial = (c.fwd * math.cos(a) + c.up * math.sin(a)).normalized()
    swing = (c.fwd * math.sin(a) - c.up * math.cos(a)).normalized()  # sens du mouvement à la descente
    centre = c.p(right=0.05 * u, up=-0.02 * u)
    right_fist = centre + radial * 0.235 * u
    rig.grip("r", right_fist, radial, swing, pole=c.d(right=1.0, up=-0.8, fwd=-0.2))
    rig.grip("l", right_fist - radial * 0.07 * u, radial, swing, pole=c.d(right=-1.0, up=-0.8, fwd=-0.2))


def rifle_port(geom):
    """Fusil tenu en travers de la poitrine (la crosse à la hanche droite, le canon vers l'épaule gauche)."""

    def fn(rig, t):
        c = rig.chest()
        u = rig.u
        barrel = c.d(up=0.75, right=-0.62, fwd=0.12)
        top = c.fwd - barrel * c.fwd.dot(barrel)
        grip = c.p(fwd=0.11 * u, up=-0.12 * u, right=0.07 * u)
        _hold_rifle(rig, geom, grip, barrel, top, left_pole=c.d(right=-1.0, up=-0.6, fwd=0.1))

    return fn


def _hold_rifle(rig, geom, grip, barrel, top, left_pole, right_pole=None):
    """Main droite à la poignée, main gauche sous le garde-main."""
    c = rig.chest()
    u = rig.u
    rig.grip("r", grip, top, barrel, pole=right_pole or c.d(right=1.0, up=-0.7, fwd=-0.3))
    fore = grip + barrel * geom["fore"] * u + top * geom["rail"] * 0.35 * u
    out = c.d(right=0.6, up=0.4, fwd=0.2)
    out = out - barrel * out.dot(barrel)
    rig.grip("l", fore, barrel, out, pole=left_pole)


def _aim_frame(rig, geom, kick=0.0, drop=0.0):
    """Fusil épaulé : la crosse au creux de l'épaule droite, le canon vers l'avant du corps. kick : recul (0 à 1)."""
    c = rig.chest()
    b = rig.body()
    u = rig.u
    barrel = b.d(fwd=1.0, up=-0.04 - drop + 0.16 * kick)
    top = b.up - barrel * b.up.dot(barrel)
    butt = rig.shoulder("r") + c.fwd * 0.03 * u + c.right * -0.03 * u + c.up * -0.02 * u - barrel * 0.03 * kick * u
    grip = butt - barrel * geom["butt"] * u - top * geom["rail"] * u
    return grip, barrel, top


def rifle_aim(geom, kneel=False):
    def fn(rig, t):
        rig.lean(6.0 if not kneel else 10.0, twist=-14.0)
        grip, barrel, top = _aim_frame(rig, geom)
        _hold_rifle(rig, geom, grip, barrel, top, left_pole=rig.chest().d(right=-0.6, up=-1.0))

    return fn


def rifle_fire(geom, kneel=False, seconds=1.0):
    """Le tir : recul brutal sur deux images puis retour à l'épaulé. Le client recale le clip à chaque coup."""

    def fn(rig, t):
        tau = t * seconds
        kick = tau / 0.04 if tau < 0.04 else math.exp(-(tau - 0.04) / 0.09)
        rig.lean((6.0 if not kneel else 10.0) - 5.0 * kick, twist=-14.0)
        grip, barrel, top = _aim_frame(rig, geom, kick=kick)
        _hold_rifle(rig, geom, grip, barrel, top, left_pole=rig.chest().d(right=-0.6, up=-1.0))

    return fn


def rifle_reload(geom, seconds=1.6):
    """Rechargement : le fusil descend et pivote, la main gauche va au chargeur, à la poche de ceinture et revient,
    puis le fusil repart en travers de la poitrine (la pose de repos qui suit)."""
    port = rifle_port(geom)

    def fn(rig, t):
        c = rig.chest()
        u = rig.u
        lower = smooth(0.0, 0.15, t) * (1 - smooth(0.85, 1.0, t))
        rig.lean(8.0 * lower)
        barrel = (c.d(fwd=1.0, up=-0.35, right=-0.35) * lower + c.d(up=0.75, right=-0.62, fwd=0.12) * (1 - lower)).normalized()
        top_wish = (c.d(up=0.4, right=-0.6) * lower + c.fwd * (1 - lower))
        top = (top_wish - barrel * top_wish.dot(barrel)).normalized()
        grip = c.p(fwd=lerp(0.11, 0.15, lower) * u, up=lerp(-0.12, -0.13, lower) * u, right=lerp(0.07, 0.05, lower) * u)
        rig.grip("r", grip, top, barrel, pole=c.d(right=1.0, up=-0.7, fwd=-0.3))
        well = grip + barrel * 0.05 * u - top * 0.06 * u
        pouch = c.p(fwd=0.05 * u, up=-0.27 * u, right=-0.1 * u)
        fore = grip + barrel * geom["fore"] * u + top * geom["rail"] * 0.35 * u
        to_well = smooth(0.12, 0.3, t) * (1 - smooth(0.36, 0.5, t)) + smooth(0.62, 0.76, t) * (1 - smooth(0.84, 0.96, t))
        to_pouch = smooth(0.36, 0.5, t) * (1 - smooth(0.52, 0.66, t))
        rest = 1 - to_well - to_pouch
        p = fore * rest + well * to_well + pouch * to_pouch
        out = c.d(right=0.6, up=0.2, fwd=0.4)
        rig.grip("l", p, barrel if rest > 0.5 else c.d(fwd=1.0), out, pole=c.d(right=-1.0, up=-0.8))
        if t >= 0.999:
            port(rig, t)

    return fn


def heal(rig, t):
    """Soin d'un blessé debout : penché vers lui, les deux mains devant à hauteur de poitrine qui enroulent un bandage."""
    rig.lean(14.0)
    c = rig.chest()
    u = rig.u
    a = math.tau * t * 2
    for side, sign, phase in (("r", 1, 0.0), ("l", -1, math.pi)):
        p = c.p(fwd=0.2 * u, up=(-0.04 + 0.025 * math.sin(a + phase)) * u, right=sign * (0.045 + 0.02 * math.cos(a + phase)) * u)
        rig.grip(side, p, c.d(up=1.0, right=-sign * 0.4), c.d(fwd=1.0), pole=c.d(right=sign, up=-1.0))


def protest(rig, t):
    """Piquet de grève : la pancarte brandie à deux mains au-dessus de la tête, levée en cadence."""
    c = rig.chest()
    b = rig.body()
    u = rig.u
    pump = 0.5 - 0.5 * math.cos(math.tau * t * 2)
    rig.lean(-3.0 * pump)
    low = c.p(fwd=0.12 * u, up=(0.06 + 0.05 * pump) * u, right=0.02 * u)
    rig.grip("r", low, b.up, c.d(fwd=1.0), pole=c.d(right=1.0, up=-1.0))
    rig.grip("l", low + b.up * 0.09 * u, b.up, c.d(fwd=1.0), pole=c.d(right=-1.0, up=-1.0))


def point(rig, t):
    """Le génie montre la direction à suivre : bras droit tendu devant, en haut, avec un temps d'insistance."""
    c = rig.chest()
    u = rig.u
    beat = math.sin(math.tau * t * 2) * smooth(0.15, 0.3, t) * (1 - smooth(0.8, 0.95, t))
    raise_ = smooth(0.0, 0.18, t) * (1 - smooth(0.85, 1.0, t))
    d = c.d(fwd=1.0, up=lerp(-1.2, 0.35 + 0.05 * beat, raise_), right=0.25)
    p = rig.shoulder("r") + d * 0.23 * u
    rig.grip("r", p, c.d(up=1.0, right=-0.3), d, pole=c.d(right=1.0, up=-0.5))
