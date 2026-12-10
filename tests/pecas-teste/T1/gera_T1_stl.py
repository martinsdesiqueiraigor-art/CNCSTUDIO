# TESTE-T1-01: STL da peça T1 por revolução da meia seção (Z, raio) em volta do eixo Z. Peça pronta: perfil externo, canal de
# alívio, furo Ø12 com ponta 118°, interno Ø18 × 15 com chanfro 0,5, canal de face Ø21 a Ø27 × 3. A rosca fica como o Ø30.
# TORNO-3D-01: perfil de hoje (igual ao T1.dxf): sem o canal de alívio, raio R2 no ombro Ø30/Ø34 (centro Z-23, raio 17), em 18 passos.
import math, struct, sys
N = 180
sec = [(-70, 0), (-33.605, 0), (-30, 6), (-15, 6), (-15, 9), (-0.5, 9), (0, 9.5), (0, 10.5), (-3, 10.5), (-3, 13.5), (0, 13.5),
       (0, 14), (-1, 15), (-23, 15)]
sec += [(-23 + 2 * math.cos(math.radians(270 - 5 * k)), 17 + 2 * math.sin(math.radians(270 - 5 * k))) for k in range(1, 18)]
sec += [(-25, 17), (-25, 20), (-45, 20), (-55, 23), (-70, 23)]
tris = []
def P(z, r, k):
    a = 2 * math.pi * k / N
    return (r * math.cos(a), r * math.sin(a), z)
for i in range(len(sec)):
    (z0, r0), (z1, r1) = sec[i], sec[(i + 1) % len(sec)]
    for k in range(N):
        a, b = P(z0, r0, k), P(z0, r0, k + 1)
        c, d = P(z1, r1, k), P(z1, r1, k + 1)
        if r0 > 1e-9:
            tris.append((a, b, d))
        if r1 > 1e-9:
            tris.append((a, d, c))
def vol(t):
    return sum((p[0]*(q[1]*s[2]-q[2]*s[1]) - p[1]*(q[0]*s[2]-q[2]*s[0]) + p[2]*(q[0]*s[1]-q[1]*s[0])) for p, q, s in t) / 6
v = vol(tris)
if v < 0:
    tris = [(a, c, b) for a, b, c in tris]
    v = -v
with open(sys.argv[1], 'wb') as f:
    f.write(b'CASILLAS T1 (revolucao)'.ljust(80, b' '))
    f.write(struct.pack('<I', len(tris)))
    for a, b, c in tris:
        u = [b[j]-a[j] for j in range(3)]; w = [c[j]-a[j] for j in range(3)]
        n = [u[1]*w[2]-u[2]*w[1], u[2]*w[0]-u[0]*w[2], u[0]*w[1]-u[1]*w[0]]
        l = math.sqrt(sum(x*x for x in n)) or 1
        f.write(struct.pack('<12fH', *(x/l for x in n), *a, *b, *c, 0))
print(f'{len(tris)} triângulos, volume {v:.0f} mm3')
