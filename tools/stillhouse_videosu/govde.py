"""Ham 360 karede robotun kendi gövdesinin, pilinin ve antenlerinin kapladığı yer. Kıpırdamayan piksellerin ortancasına bakılarak elle çizildi (antenler iki kayıtta farklı duruyor)."""
import numpy as np, cv2
PIL = [(455, 74), (500, 70), (545, 105), (640, 200), (640, 700), (560, 700), (520, 520), (494, 520), (432, 450), (462, 340), (460, 250), (440, 170), (462, 130)]
GOVDE = [(800, 50), (784, 108), (884, 215), (876, 310), (888, 410), (812, 535), (745, 530), (780, 700), (640, 700), (640, 50)]
ANTEN = [[[(876, 224), (940, 220), (1012, 217)], [(880, 412), (950, 430), (1032, 456)]], [[(876, 222), (940, 224), (1010, 235), (1076, 252)], [(880, 412), (960, 409), (1025, 399), (1070, 384)]]]
def maske(v, pay=20):
    "1: robotun kendisi. Kenarı yumuşak"
    m = np.zeros((720, 1280), np.uint8); cv2.fillPoly(m, [np.array(PIL), np.array(GOVDE)], 255); [cv2.polylines(m, [np.array(a)], False, 255, pay) for a in ANTEN[v]]; return cv2.GaussianBlur(m, (0, 0), 2.5).astype(np.float32) / 255
