import numpy as np
BAT = {0: 30, 3: 34, 4: 34, 5: 28, 6: 32, 7: 38, 8: 30}
def gira(v, o, e, g):
    e = e / np.linalg.norm(e); a = np.radians(g); p = v - o; return o + p * np.cos(a) + np.cross(e, p) * np.sin(a) + np.outer(p @ e, e) * (1 - np.cos(a))
