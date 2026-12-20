using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

// Only the recipient chooses the desktop filename. Never derive a photo
// identity from a pixel, grid position, recent item or viewer launch intent.
static class PhotoOriginal {
    internal static string Digest(Stream s) {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","").ToLowerInvariant();
    }
    internal static void Commit(string tmp,string directory,string fileName,CancellationToken token){
        for(int i=0;i<1000;i++){
            string name=i==0?fileName:Path.GetFileNameWithoutExtension(fileName)+" ("+i+")"+Path.GetExtension(fileName);
            string path=Path.Combine(directory,name);
            token.ThrowIfCancellationRequested();
            try{File.Move(tmp,path);return;}
            catch(IOException){if(!File.Exists(path)&&!Directory.Exists(path))throw;}
        }
        throw new IOException();
    }
}
