using UnityEngine;
using System.IO;
using System.Threading;

namespace M2
{
    // Attach to the listener only during an explicit release test. No disk IO
    // or allocations on the audio thread. Capture short, mono fold-downs.
    public sealed class SmokeMonitor:MonoBehaviour
    {
        float[] buffer;
        int offset;
        volatile bool recording;
        public void Begin(){
            buffer=new float[AudioSettings.outputSampleRate*6];
            offset=0;
            recording=true;
        }
        void OnAudioFilterRead(float[] data,int channels){
            if(!recording)return;
            for(int i=0;i<data.Length && offset<buffer.Length;i+=channels)
                buffer[offset++]=channels==1?data[i]:(data[i]+data[i+1])*.5f;
        }
        public void Finish(string path){
            if(!recording)return;
            recording=false;
            int n=Volatile.Read(ref offset);
            int hz=AudioSettings.outputSampleRate;
            if(n<=0)return;
            using var file=new BinaryWriter(File.Create(path));
            file.Write(0x46464952);file.Write(36+n*2);file.Write(0x45564157);
            file.Write(0x20746d66);file.Write(16);file.Write((short)1);file.Write((short)1);
            file.Write(hz);file.Write(hz*2);file.Write((short)2);file.Write((short)16);
            file.Write(0x61746164);file.Write(n*2);
            for(int i=0;i<n;i++)file.Write((short)(Mathf.Clamp(buffer[i],-1,1)*32767));
        }
    }
}
