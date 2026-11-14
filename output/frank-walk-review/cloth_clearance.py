"""Projected surface clearance between the legs and both skirt panels, in metres."""
import numpy as np

def sample_points(pos,samples):
    vertices,leg_tri,_,_=samples
    return np.concatenate([pos[vertices],pos[leg_tri].mean(1),
        (pos[leg_tri[:,0]]+pos[leg_tri[:,1]])*.5,
        (pos[leg_tri[:,1]]+pos[leg_tri[:,2]])*.5,
        (pos[leg_tri[:,2]]+pos[leg_tri[:,0]])*.5])

def correction(pos,samples,margin=.025):
    points=sample_points(pos,samples);push=np.zeros((2,len(pos)))
    for side,(direction,triangles) in enumerate([(1,samples[2]),(-1,samples[3])]):
        for ids in triangles:
            p=pos[ids];a,b,c=p[:,:2]
            det=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
            if abs(det)<1e-9:continue
            mask=(points[:,0]>=p[:,0].min()-1e-6)&(points[:,0]<=p[:,0].max()+1e-6)&(points[:,1]>=p[:,1].min()-1e-6)&(points[:,1]<=p[:,1].max()+1e-6)
            q=points[mask]
            u=((b[1]-c[1])*(q[:,0]-c[0])+(c[0]-b[0])*(q[:,1]-c[1]))/det
            v=((c[1]-a[1])*(q[:,0]-c[0])+(a[0]-c[0])*(q[:,1]-c[1]))/det
            inside=(u>=-1e-5)&(v>=-1e-5)&(u+v<=1+1e-5)
            if not inside.any():continue
            z=u[inside]*p[0,2]+v[inside]*p[1,2]+(1-u[inside]-v[inside])*p[2,2]
            amount=max(0.,float(np.max(direction*(q[inside,2]-z)+margin)))
            push[side,ids]=np.maximum(push[side,ids],amount)
    return push

def build_samples(rest,triangles,joints,weights,names):
    leg_ids=[i for i,n in enumerate(names) if any(k in n for k in ('UpperLeg','LowerLeg','Foot'))]
    coat_ids=[i for i,n in enumerate(names) if n.startswith('Coat')]
    leg_weight=np.sum(np.where(np.isin(joints,leg_ids),weights,0),axis=1)
    coat_weight=np.sum(np.where(np.isin(joints,coat_ids),weights,0),axis=1)
    leg=(leg_weight>.2)&(rest[:,1]>.35)&(rest[:,1]<.94)
    coat=(coat_weight>.001)&(rest[:,1]<1.0)
    leg_tri=triangles[np.all(leg[triangles],axis=1)]
    coat_tri=triangles[np.all(coat[triangles],axis=1)]
    front=coat_tri[rest[coat_tri].mean(1)[:,2]>.14]
    back=coat_tri[rest[coat_tri].mean(1)[:,2]<-.14]
    return np.flatnonzero(leg),leg_tri,front,back

def clearance(pos,samples,direction=1,details=False):
    vertices,leg_tri,front,back=samples
    points=sample_points(pos,samples)
    nearest=np.full(len(points),-np.inf)
    for ids in (front if direction>0 else back):
        p=pos[ids];a,b,c=p[:,:2]
        det=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(det)<1e-9:continue
        box=(points[:,0]>=p[:,0].min()-1e-6)&(points[:,0]<=p[:,0].max()+1e-6)&(points[:,1]>=p[:,1].min()-1e-6)&(points[:,1]<=p[:,1].max()+1e-6)
        selected=np.flatnonzero(box)
        q=points[selected]
        u=((b[1]-c[1])*(q[:,0]-c[0])+(c[0]-b[0])*(q[:,1]-c[1]))/det
        v=((c[1]-a[1])*(q[:,0]-c[0])+(a[0]-c[0])*(q[:,1]-c[1]))/det
        inside=(u>=-1e-5)&(v>=-1e-5)&(u+v<=1+1e-5)
        selected=selected[inside];u=u[inside];v=v[inside]
        z=direction*(u*p[0,2]+v*p[1,2]+(1-u-v)*p[2,2])
        nearest[selected]=np.maximum(nearest[selected],z)
    covered=np.isfinite(nearest)
    gap=nearest[covered]-direction*points[covered,2]
    if details and covered.any():
        k=np.flatnonzero(covered)[np.argmin(gap)]
        return {'gap':float(gap.min()),'leg_point':points[k].tolist(),'cloth_z':float(direction*nearest[k]),'covered':int(covered.sum())}
    return float(gap.min()) if covered.any() else 1.0
