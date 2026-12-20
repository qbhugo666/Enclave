package cn.feidi.enclave;

import android.app.Activity;
import android.os.Bundle;
import android.view.Gravity;
import android.view.WindowManager;
import android.widget.TextView;

public final class Edge extends Activity {
    private static Edge active;
    private Receiver receiver;
    static void endSession(){if(active!=null)active.finish();}
    @Override protected void onCreate(Bundle state){
        super.onCreate(state);
        if(!Channel.current(getIntent().getStringExtra("session"))){finish();return;}
        setFinishOnTouchOutside(false);
        float density=getResources().getDisplayMetrics().density;
        TextView label=new TextView(this);
        label.setGravity(Gravity.CENTER);label.setText("飞\n地");label.setTextSize(14);
        label.setTextColor(0xffffffff);label.setBackground(Home.shape(0xee202321,Math.round(16*density)));
        label.setContentDescription("拖图到电脑，轻点关闭");
        label.setOnClickListener(v->finish());
        receiver=new Receiver(this,label,label,true);
        setContentView(label);
        getWindow().setGravity(Gravity.RIGHT|Gravity.CENTER_VERTICAL);
        getWindow().setLayout(Math.round(40*density),Math.round(92*density));
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL|
                WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE);
        active=this;
        Channel.signal("EDGE");
    }
    @Override protected void onStop(){super.onStop();finish();}
    @Override protected void onDestroy(){
        if(receiver!=null)receiver.destroy();
        if(active==this){active=null;Channel.signal("HIDE");}
        super.onDestroy();
    }
}
