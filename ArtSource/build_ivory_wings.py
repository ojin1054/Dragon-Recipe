"""Build the adult ivory-veined wing in model space, then serialize around the rig pivots."""
import numpy as np
from PIL import Image

from build_fauna import Sculpt


def shoulder_seam(body, count):
    anchor = np.array([body["anchor"][axis] for axis in "xyz"])
    triangles = []
    for group in body["groups"]:
        points = np.asarray(group["points"]).reshape(-1, 3) + anchor
        triangles.extend(points[np.asarray(group["indices"]).reshape(-1, 3)])
    a, b, c = np.moveaxis(np.array(triangles), 1, 0)
    b, c = b - a, c - a
    det = b[:, 1]*c[:, 2] - b[:, 2]*c[:, 1]
    valid = abs(det) > 1e-8
    denom = np.where(valid, det, 1)
    seam = []
    for z in np.linspace(.62, -.57, count):
        y = .29 + .24*(z + .57)/1.19
        u = ((y-a[:, 1])*c[:, 2] - (z-a[:, 2])*c[:, 1])/denom
        w = (b[:, 1]*(z-a[:, 2]) - b[:, 2]*(y-a[:, 1]))/denom
        hits = valid & (u >= 0) & (w >= 0) & (u+w <= 1)
        seam.append([max((a[:, 0]+u*b[:, 0]+w*c[:, 0])[hits]), y, z])
    return np.array(seam)


def texture(path):
    # Six horizontal panels in one atlas. Ribs are continuous along t; branches fade into the sail.
    height, width = 768, 512
    y, x = np.mgrid[:height, :width]
    t = (x+.5)/width
    strip = (1-(y+.5)/height)*6
    u = strip % 1
    base = [38, 75, 89] + np.sin(np.pi*t)[..., None]*np.array([43, 46, 32])
    main = np.exp(-(np.minimum(u, 1-u)/(.085-.045*t))**2)
    line = abs(((t*3.25+.62*u+.12*np.sin(np.pi*u)+np.floor(strip)*.23+.5) % 1)-.5)
    branch = np.exp(-(line/.045)**2)*(1-u)**1.5*np.sin(np.pi*t)
    strength = np.clip(.72*main+.70*branch, 0, 1)[..., None]
    color = base + (np.array([206,185,140])-base)*strength
    edge = np.clip((t-.89)/.11, 0, 1)[..., None]
    color += (np.array([37,61,69])-color)*(.58*edge*edge*(3-2*edge))
    Image.fromarray(np.uint8(np.rint(color))).save(path)


def apply_wings(data):
    parts = {p["path"]:p for p in data["parts"]}
    seam = shoulder_seam(parts["Body"], 17)
    root = seam[0]
    elbow = root + [1.08,.19,.03]
    wrist = root + [1.96,.68,.53]
    tips = np.array([[5.65,1.32,-1.46],[5.12,.86,-1.63],[4.42,.46,-1.82],
                     [3.55,.22,-2.06],[2.18,.14,-1.98],[1.14,.28,-1.19]])

    def forearm(t):
        return (1-t)*elbow + t*wrist + np.array([-.035,.065,-.012])*np.sin(np.pi*t)

    def tube(mesh, points, radii, shade):
        mesh.sweep([(*point, r, r) for point,r in zip(points,radii)],shade,8)

    arm, fingers = Sculpt(), Sculpt()
    t = np.linspace(-.07,1,12)
    tube(arm, root+(elbow-root)*t[:,None]+np.sin(np.pi*t[:,None])*[0,.06,.02],
         .092+.018*np.sin(np.pi*np.maximum(t,0))*(1-t)-.032*t, "skin")
    tube(arm,[forearm(v) for v in np.linspace(0,1,11)],np.linspace(.064,.032,11),"skin")
    curves = []
    t = np.linspace(0,1,len(seam))[:,None]
    for i,(start,tip) in enumerate(zip([1,.97,.91,.78,.53,.22],tips)):
        curve = (1-t)*forearm(start)+t*tip+np.sin(np.pi*t)*[.13,.18,-.05]
        curves.append(curve)
        tube(fingers,curve+[0,.016,0],np.linspace(.039 if i<2 else .027,.004,len(t)),"wingRib")
    curves.append(seam)

    def group(points, faces, color, sign, anchor):
        points = np.array(points)*[sign,1,1]-anchor
        faces = np.asarray(faces)
        return dict(color=color,points=points.round(5).ravel().tolist(),
                    indices=(faces if sign==1 else faces[:,::-1]).ravel().tolist())

    # Separate upper and lower vertices give the thin membrane outward normals from either view.
    positions, uvs, faces = [], [], []
    columns = 9
    for panel,(leading,trailing) in enumerate(zip(curves,curves[1:])):
        for surface in (1,-1):
            for row,(a,b) in enumerate(zip(leading,trailing)):
                t = row/(len(seam)-1)
                for col,u in enumerate(np.linspace(0,1,columns)):
                    arch = np.sin(np.pi*u)
                    offset = [0,.072*arch*np.sin(np.pi*t)+surface*.004,
                              (.34 if panel<5 else 0)*arch*t*t]
                    positions.append((1-u)*a+u*b+offset)
                    uvs.append([t,(panel+u)/6])
                    if row and col:
                        j = len(positions)-1
                        for tri in [(j-columns-1,j-1,j),(j-columns-1,j,j-columns)]:
                            p,q,r = (positions[i] for i in tri)
                            faces.append(tri if surface*np.cross(q-p,r-p)[1]>=0 else tri[::-1])
    # Fill the small triangle enclosed by the upper arm, forearm and innermost panel.
    for surface in (1,-1):
        start = len(positions)
        for pt in (root,elbow,forearm(.22)):
            positions.append(pt+[0,.004*surface,0])
            uvs.append([.02,.997])
        p,q,r=positions[-3:]
        tri=(start,start+1,start+2)
        faces.append(tri if surface*np.cross(q-p,r-p)[1]>=0 else tri[::-1])

    for side,sign in [('L',-1),('R',1)]:
        wing = 'Wing'+side
        for path,pivot,mesh in [(wing,root,None),(wing+'/Arm',elbow,arm),
                                (wing+'/Tip',wrist,fingers),(wing+'/Membrane',wrist,None)]:
            part = parts[path]
            anchor = pivot*[sign,1,1]
            part["anchor"] = dict(zip("xyz",anchor.tolist()))
            if mesh is not None:
                part["groups"] = [group(mesh.vertices,mesh.faces,mesh.colors[0],sign,anchor)]
            elif path.endswith('/Membrane'):
                sail = group(positions,faces,'wing',sign,anchor)
                sail['uv'] = np.array(uvs).round(6).ravel().tolist()
                part["groups"] = [sail]
    data["palette"].append(dict(key="wingRib",hex="b8ae90"))
    data["wingTexture"] = True
