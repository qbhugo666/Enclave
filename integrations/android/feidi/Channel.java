package cn.feidi.enclave;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.net.Uri;
import android.os.Binder;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.ParcelFileDescriptor;
import android.os.SystemClock;
import java.io.DataOutputStream;
import java.io.FileNotFoundException;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

// Only the already authorised ADB shell can open a session. No URI, path or
// byte is selected by the computer. An offer exists only after a local gesture.
public final class Channel extends ContentProvider {
    interface Result { void done(boolean saved); }
    private static final Handler main=new Handler(Looper.getMainLooper());
    private static final ExecutorService events=Executors.newSingleThreadExecutor();
    private static final ExecutorService files=Executors.newSingleThreadExecutor();
    private static OutputStream line;
    private static String session;
    private static Ticket pending;
    private static final class Ticket {
        final String id=UUID.randomUUID().toString().replace("-","");
        final Uri uri;
        final Result result;
        final long expiry=SystemClock.elapsedRealtime()+12000;
        boolean taken;
        Ticket(Uri uri, Result result){this.uri=uri;this.result=result;}
    }
    private static void check(){
        if(Binder.getCallingUid()!=2000)throw new SecurityException();
    }
    static synchronized boolean ready(){return session!=null;}
    static synchronized boolean current(String id){return session!=null && session.equals(id);}
    static synchronized void signal(String message){
        final OutputStream dest=line;
        if(dest==null)return;
        events.execute(()->{
            try{
                dest.write((message+"\n").getBytes(StandardCharsets.US_ASCII));
                dest.flush();
            }catch(IOException e){synchronized(Channel.class){if(dest==line)disconnect();}}
        });
    }
    static synchronized boolean offer(Uri uri,boolean drop,Result result){
        if(!ready()||pending!=null||uri==null||!"content".equals(uri.getScheme())||
            uri.getAuthority()==null||uri.getAuthority().endsWith("cn.feidi.enclave.link"))return false;
        Ticket t=pending=new Ticket(uri,result);
        signal((drop?"DROP ":"SHARE ")+t.id);
        main.postDelayed(()->finish(t,false),120000);
        main.postDelayed(()->{synchronized(Channel.class){if(!t.taken)finish(t,false);}},12000);
        return true;
    }
    static synchronized void cancel(Result r){
        if(pending!=null&&pending.result==r)finish(pending,false);
    }
    private static synchronized void finish(Ticket t,boolean saved){
        if(t==null||t!=pending)return;
        pending=null;
        main.post(()->t.result.done(saved));
    }
    private static synchronized void disconnect(){
        try{if(line!=null)line.close();}catch(IOException ignored){}
        line=null;session=null;
        finish(pending,false);
        main.post(Edge::endSession);
    }
    @Override public boolean onCreate(){return true;}
    @Override public ParcelFileDescriptor openFile(Uri uri,String mode) throws FileNotFoundException {
        check();
        List<String> p=uri.getPathSegments();
        if(!"r".equals(mode)||p.size()<2||!p.get(1).matches("[0-9a-f]{32}"))throw new FileNotFoundException();
        synchronized(Channel.class){
            try{
                if(p.size()==2&&"listen".equals(p.get(0))){
                    if(line!=null)disconnect();
                    ParcelFileDescriptor[] f=ParcelFileDescriptor.createPipe();
                    line=new ParcelFileDescriptor.AutoCloseOutputStream(f[1]);
                    session=p.get(1);
                    signal("FEIDI1");
                    return f[0];
                }
                Ticket t=pending;
                if(p.size()==3&&"take".equals(p.get(0))&&current(p.get(1))&&t!=null&&
                    t.id.equals(p.get(2))&&!t.taken&&SystemClock.elapsedRealtime()<=t.expiry){
                    ParcelFileDescriptor[] f=ParcelFileDescriptor.createPipe();
                    t.taken=true;
                    files.execute(()->write(t,f[1]));
                    return f[0];
                }
            }catch(IOException e){throw new FileNotFoundException();}
        }
        throw new FileNotFoundException();
    }
    private void write(Ticket t,ParcelFileDescriptor pipe){
        try(DataOutputStream out=new DataOutputStream(new ParcelFileDescriptor.AutoCloseOutputStream(pipe));
            InputStream in=getContext().getContentResolver().openInputStream(t.uri)){
            if(in==null)throw new IOException();
            MessageDigest digest=MessageDigest.getInstance("SHA-256");
            out.writeInt(0x46444931);
            byte[] bytes=new byte[65536];int total=0;
            for(int n;(n=in.read(bytes))>0;){
                synchronized(Channel.class){if(t!=pending)throw new IOException();}
                if((total+=n)>96*1024*1024)throw new IOException();
                digest.update(bytes,0,n);
                out.writeInt(n);
                out.write(bytes,0,n);
            }
            if(total==0)throw new IOException();
            out.writeInt(0);
            out.write(digest.digest());
        }catch(Exception e){
            signal(e instanceof SecurityException?"DENIED":"UNREADABLE");
            finish(t,false);
        }
    }
    @Override public Bundle call(String method,String arg,Bundle extras){
        check();
        synchronized(Channel.class){
            if(current(arg)&&"close".equals(method))disconnect();
            if(current(arg)&&"hide".equals(method))main.post(Edge::endSession);
            if(current(arg)&&pending!=null&&method.endsWith(pending.id)){
                if(method.equals("ok"+pending.id)&&pending.taken)finish(pending,true);
                else if(method.equals("no"+pending.id))finish(pending,false);
            }
        }
        return Bundle.EMPTY;
    }
    @Override public String getType(Uri u){return null;}
    @Override public Cursor query(Uri u,String[] p,String s,String[] a,String o){return null;}
    @Override public Uri insert(Uri u,ContentValues v){throw new UnsupportedOperationException();}
    @Override public int update(Uri u,ContentValues v,String s,String[] a){throw new UnsupportedOperationException();}
    @Override public int delete(Uri u,String s,String[] a){throw new UnsupportedOperationException();}
}
