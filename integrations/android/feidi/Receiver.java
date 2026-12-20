package cn.feidi.enclave;

import android.app.Activity;
import android.content.ClipData;
import android.content.ClipDescription;
import android.view.DragAndDropPermissions;
import android.view.DragEvent;
import android.view.View;
import android.widget.TextView;

// Android grants the destination Activity access only after an actual drop.
final class Receiver implements View.OnDragListener,Channel.Result {
    private final Activity owner;
    private final TextView label;
    private final boolean edge;
    private DragAndDropPermissions grant;
    private boolean busy;
    private CharSequence idle;
    Receiver(Activity host,View target,TextView text,boolean edge){
        owner=host;label=text;this.edge=edge;
        target.setOnDragListener(this);
    }
    @Override public boolean onDrag(View view,DragEvent e){
        switch(e.getAction()){
            case DragEvent.ACTION_DRAG_STARTED:
                ClipDescription d=e.getClipDescription();
                if(busy||!Channel.ready()||d==null||
                    !(d.hasMimeType("image/*")||d.hasMimeType("application/octet-stream")))return false;
                idle=label.getText();
                if(edge)Channel.signal("LIFT");
                label.setText(edge?"→":"拖到这里发送");
                return true;
            case DragEvent.ACTION_DRAG_ENTERED:
                label.setText(edge?"↓":"松手发送");return true;
            case DragEvent.ACTION_DROP:
                ClipData data=e.getClipData();
                if(busy||data==null||data.getItemCount()!=1||data.getItemAt(0).getUri()==null){
                    Channel.signal("ONE");return false;
                }
                try{
                    grant=owner.requestDragAndDropPermissions(e);
                    busy=Channel.offer(data.getItemAt(0).getUri(),edge,this);
                }catch(RuntimeException ignored){busy=false;}
                if(!busy)release();
                else label.setText(edge?"…":"正在传送…");
                return busy;
            case DragEvent.ACTION_DRAG_ENDED:
                if(edge)Channel.signal("END");
                if(!busy&&idle!=null)label.setText(idle);
                return true;
            default:return true;
        }
    }
    private void release(){
        if(grant!=null){grant.release();grant=null;}
    }
    void destroy(){Channel.cancel(this);release();}
    public void done(boolean saved){
        release();busy=false;
        if(owner.isFinishing()||owner.isDestroyed())return;
        if(edge)label.setText("飞\n地");
        else label.setText(saved?"已保存到电脑桌面":"未保存，请检查连接或重新分享");
    }
}
