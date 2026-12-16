#!/usr/bin/env python3
"""Vorschau der Körperformen (docs/bilder/koerperformen.png): Haut von vorn und seitlich.
Erst die verformten Netze exportieren:  mkdir -p /tmp/shapes && NS_SHAPE_EXPORT=/tmp/shapes bash Tests/run_tests.sh
dann:  python3 tools/anatomy/preview_shapes.py   (braucht numpy, matplotlib)"""
import numpy as np, struct, matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
def load(p):
    b=open(p,'rb').read(); n=struct.unpack('<i',b[:4])[0]; P=np.frombuffer(b[4:4+12*n],dtype='<f4').reshape(-1,3)
    o=4+12*n; m=struct.unpack('<i',b[o:o+4])[0]; I=np.frombuffer(b[o+4:o+4+4*m],dtype='<i4').reshape(-1,3); return P,I
ids=[('mann','Mann 25 J. (Referenz)'),('frau','Frau 25 J.'),('frau80','Frau 80 J.'),('kind6','Junge 6 J.'),('kind2','Mädchen 2 J.')]
fig,axs=plt.subplots(2,5,figsize=(20,11),facecolor='#14161a')
L=np.array([0.3,0.5,0.8]); L/=np.linalg.norm(L)
for c,(i,lab) in enumerate(ids):
    P,I=load(f'/tmp/shapes/{i}.bin'); H=P[:,1].max()-P[:,1].min(); P=(P-[0,P[:,1].min(),0])/H
    for r,view in enumerate(['front','side']):
        ax=axs[r,c]; ax.set_facecolor('#14161a')
        Q=P.copy()
        if view=='side': Q=np.c_[-P[:,2],P[:,1],P[:,0]]
        T=Q[I]; n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12
        vis=n[:,2]>0; T=T[vis]; n=n[vis]; order=np.argsort(T[:,:,2].mean(1)); T=T[order]; n=n[order]
        sh=np.clip(n@L,0,1)*0.75+0.25
        col=np.c_[0.86*sh,0.68*sh,0.56*sh]
        ax.add_collection(PolyCollection(T[:,:,:2],facecolors=col,edgecolors='none'))
        ax.set_xlim(-0.35,0.35); ax.set_ylim(-0.02,1.02); ax.set_aspect('equal'); ax.axis('off')
        if r==0: ax.set_title(lab,color='white',fontsize=14)
plt.suptitle('Körperformen aus MakeHuman auf dem Anatomiemodell (alle auf gleiche Höhe skaliert)',color='white',fontsize=15)
plt.tight_layout(); import os
plt.savefig(os.path.join(os.path.dirname(__file__), '..', '..', 'docs', 'bilder', 'koerperformen.png'),dpi=80,facecolor='#14161a')
