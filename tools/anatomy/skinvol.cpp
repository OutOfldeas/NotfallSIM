// Volumen aus der Originalhaut: Oberfläche rastern, Abstandsfeld, von außen fluten, schließen
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <cmath>
#include <vector>
#include <algorithm>
#include <omp.h>
typedef unsigned char u8; typedef long long ll;
int X,Y,Z; double P; double O[3];
inline ll I(int x,int y,int z){return ((ll)z*Y+y)*X+x;}
static void edt1(float*f,int n,int s,std::vector<float>&g,std::vector<int>&v,std::vector<float>&zz){
  for(int i=0;i<n;i++)g[i]=f[(ll)i*s]; int k=0;v[0]=0;zz[0]=-1e20f;zz[1]=1e20f;
  for(int q=1;q<n;q++){float t;while(1){int p=v[k];t=((g[q]+(float)q*q)-(g[p]+(float)p*p))/(2.f*(q-p));if(t<=zz[k]&&k>0)k--;else break;} if(t<=zz[k]){v[k]=q;zz[k+1]=1e20f;continue;} k++;v[k]=q;zz[k]=t;zz[k+1]=1e20f;}
  k=0;for(int q=0;q<n;q++){while(zz[k+1]<q)k++;float d=q-v[k];f[(ll)q*s]=d*d+g[v[k]];}
}
static void edt(std::vector<float>&d){
  #pragma omp parallel
  {int m=std::max(X,std::max(Y,Z))+2;std::vector<float>g(m),zz(m+1);std::vector<int>v(m);
   #pragma omp for schedule(static)
   for(int z=0;z<Z;z++)for(int y=0;y<Y;y++)edt1(&d[I(0,y,z)],X,1,g,v,zz);
   #pragma omp for schedule(static)
   for(int z=0;z<Z;z++)for(int x=0;x<X;x++)edt1(&d[I(x,0,z)],Y,X,g,v,zz);
  }
  // z-Richtung blockweise (Zugriffsmuster)
  #pragma omp parallel
  {int m=Z+2;std::vector<float>g(m),zz(m+1);std::vector<int>v(m);const int B=16;std::vector<float>buf((size_t)B*Z);
   #pragma omp for schedule(static)
   for(int y=0;y<Y;y++)for(int x0=0;x0<X;x0+=B){int b=std::min(B,X-x0);for(int z=0;z<Z;z++){float*r=&d[I(x0,y,z)];for(int k=0;k<b;k++)buf[(size_t)k*Z+z]=r[k];}
     for(int k=0;k<b;k++)edt1(&buf[(size_t)k*Z],Z,1,g,v,zz);for(int z=0;z<Z;z++){float*r=&d[I(x0,y,z)];for(int k=0;k<b;k++)r[k]=buf[(size_t)k*Z+z];}}
  }
}
static ll flood(const std::vector<float>&d,float r2,std::vector<u8>&e){
  std::fill(e.begin(),e.end(),0);std::vector<ll>st;ll s0=getenv("OBEN")?(ll)X*Y*Z-1:0;st.push_back(s0);e[s0]=1;ll n=0;const ll sx=1,sy=X,sz=(ll)X*Y;
  while(!st.empty()){ll i=st.back();st.pop_back();n++;int x=i%X,y=(i/X)%Y,z=i/sz;
    #define T(c,j) if(c&&!e[j]&&d[j]>r2){e[j]=1;st.push_back(j);}
    T(x>0,i-sx)T(x<X-1,i+sx)T(y>0,i-sy)T(y<Y-1,i+sy)T(z>0,i-sz)T(z<Z-1,i+sz)}
  return n;}
int main(int c,char**a){
  // skinvol tri.bin(float32 v0v1v2) ntri ox oy oz pitch X Y Z test.bin ntest out.bin r [plugs.bin nplug]
  FILE*f=fopen(a[1],"rb");ll n=atoll(a[2]);std::vector<float>t(n*9);if(fread(t.data(),4,n*9,f)!=(size_t)n*9)return 1;fclose(f);
  for(int k=0;k<3;k++)O[k]=atof(a[3+k]);P=atof(a[6]);X=atoi(a[7]);Y=atoi(a[8]);Z=atoi(a[9]);
  int nt=atoi(a[11]);std::vector<float>q(nt*3);f=fopen(a[10],"rb");if(fread(q.data(),4,nt*3,f)!=(size_t)nt*3)return 1;fclose(f);
  ll N=(ll)X*Y*Z;std::vector<float>d(N,1e12f);
  for(ll i=0;i<n;i++){float*v=&t[9*i];double e1[3],e2[3],l1=0,l2=0,l3=0;for(int k=0;k<3;k++){e1[k]=v[3+k]-v[k];e2[k]=v[6+k]-v[k];l1+=e1[k]*e1[k];l2+=e2[k]*e2[k];l3+=(e1[k]-e2[k])*(e1[k]-e2[k]);}
    int m=(int)ceil(sqrt(std::max(l1,std::max(l2,l3)))/(0.45*P))+1;for(int p=0;p<=m;p++)for(int r=0;r<=m-p;r++){double u=(double)p/m,w=(double)r/m;int g[3];for(int k=0;k<3;k++)g[k]=(int)floor((v[k]+e1[k]*u+e2[k]*w-O[k])/P);if(g[0]>=0&&g[0]<X&&g[1]>=0&&g[1]<Y&&g[2]>=0&&g[2]<Z)d[I(g[0],g[1],g[2])]=0;}}
  if(c>14){int np=atoi(a[15]);std::vector<float>pl(np*4);f=fopen(a[14],"rb");if(fread(pl.data(),4,np*4,f)!=(size_t)np*4)return 1;fclose(f);
    for(int i=0;i<np;i++){double R=pl[4*i+3];int r=(int)ceil(R/P);int g[3];for(int k=0;k<3;k++)g[k]=(int)floor((pl[4*i+k]-O[k])/P);for(int z=-r;z<=r;z++)for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++)if((x*x+y*y+z*z)*P*P<=R*R){int xx=g[0]+x,yy=g[1]+y,zz=g[2]+z;if(xx>=0&&xx<X&&yy>=0&&yy<Y&&zz>=0&&zz<Z)d[I(xx,yy,zz)]=0;}}}
  edt(d);fprintf(stderr,"Abstandsfeld fertig\n");
  std::vector<u8>e(N);double R=atof(a[13]);
  if(R<0){for(double r=0.0004;r<=0.006;r+=0.0004){float r2=(float)(r/P*r/P);ll k=flood(d,r2,e);int bad=0;for(int i=0;i<nt;i++){int g[3];for(int j=0;j<3;j++)g[j]=(int)floor((q[3*i+j]-O[j])/P);bad+=e[I(g[0],g[1],g[2])];}printf("r=%.4f außen %.1f%% innere Testpunkte geflutet %d/%d\n",r,100.0*k/N,bad,nt);fflush(stdout);if(!bad)break;}return 0;}
  float r2=(float)(R/P*R/P);flood(d,r2,e);int bad=0;for(int i=0;i<nt;i++){int g[3];for(int j=0;j<3;j++)g[j]=(int)floor((q[3*i+j]-O[j])/P);bad+=e[I(g[0],g[1],g[2])];}printf("r=%.4f geflutet %d/%d\n",R,bad,nt);
  // Schließen: Abstand zur Außenmenge, minus r
  #pragma omp parallel for
  for(ll i=0;i<N;i++)d[i]=e[i]?0.f:1e12f;
  edt(d);
  #pragma omp parallel for
  for(ll i=0;i<N;i++)d[i]=(float)(sqrt(d[i])*P-R);
  f=fopen(a[12],"wb");fwrite(d.data(),4,N,f);fclose(f);return 0;}
