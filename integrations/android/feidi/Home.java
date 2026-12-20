package cn.feidi.enclave;

import android.app.Activity;
import android.content.ClipData;
import android.content.Intent;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Bundle;
import android.view.Gravity;
import android.view.View;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

public final class Home extends Activity implements Channel.Result {
    private TextView title,detail,button;
    private boolean sending;
    private Uri selected;
    private Receiver receiver;
    private int dp(int size){return Math.round(getResources().getDisplayMetrics().density*size);}
    private TextView text(LinearLayout box,String text,int size,int color,int space){
        TextView v=new TextView(this);
        v.setTextSize(size);v.setTextColor(color);v.setGravity(Gravity.CENTER);
        v.setText(text);v.setLineSpacing(dp(4),1);
        LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(-1,-2);
        params.topMargin=dp(space);box.addView(v,params);
        return v;
    }
    static GradientDrawable shape(int color,int radius){
        GradientDrawable shape=new GradientDrawable();
        shape.setColor(color);shape.setCornerRadius(radius);return shape;
    }
    @Override protected void onCreate(Bundle state){
        super.onCreate(state);
        // This screen is meant to be used through the desktop mirror.
        LinearLayout box=new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);box.setGravity(Gravity.CENTER);
        box.setPadding(dp(24),dp(22),dp(24),dp(22));
        ImageView icon=new ImageView(this);
        icon.setImageResource(R.drawable.brand);
        box.addView(icon,dp(68),dp(68));
        title=text(box,"飞地",26,0xff111111,20);
        title.setTypeface(Typeface.DEFAULT,Typeface.BOLD);
        detail=text(box,"",15,0xff646460,12);
        button=text(box,"保存到电脑桌面",16,0xffffffff,26);
        button.setPadding(dp(12),dp(14),dp(12),dp(14));
        button.setBackground(shape(0xff202321,dp(16)));
        button.setFilterTouchesWhenObscured(true);
        button.setOnClickListener(v->{
            if(sending||selected==null)return;
            sending=Channel.offer(selected,false,this);
            if(sending){button.setEnabled(false);button.setText("正在传送…");}
            else detail.setText("请先用电脑上的飞地连接这台手机");
        });
        setContentView(box);
        if(Intent.ACTION_SEND.equals(getIntent().getAction())){
            try{
                ClipData c=getIntent().getClipData();
                Uri uri=android.os.Build.VERSION.SDK_INT>=33
                    ?getIntent().getParcelableExtra(Intent.EXTRA_STREAM,Uri.class)
                    :getIntent().getParcelableExtra(Intent.EXTRA_STREAM);
                if(c!=null && c.getItemCount()==1){
                    Uri other=c.getItemAt(0).getUri();
                    if(uri==null)uri=other;
                    else if(other!=null&&!uri.equals(other))uri=null;
                }
                if((c==null||c.getItemCount()==1)&&uri!=null&&"content".equals(uri.getScheme()))selected=uri;
            }catch(RuntimeException ignored){}
            title.setText("发送到电脑");
            detail.setText(selected==null?"请选择一张本地图片":"仅传送刚刚分享的这一张图片");
            if(selected==null)button.setVisibility(View.GONE);
        }else{
            button.setVisibility(View.GONE);
            receiver=new Receiver(this,box,detail,false);
            explain();
        }
    }
    private void explain(){
        detail.setText(Channel.ready()?"将一张图片拖到这里\n也可以在相册中点「分享 → 飞地」":
            "先在电脑上打开飞地并连接手机\n再从相册分享一张图片给飞地");
    }
    @Override public void done(boolean saved){
        if(isDestroyed()||isFinishing())return;
        sending=false;
        if(saved){
            detail.setText("已保存到电脑桌面");button.setVisibility(View.GONE);
            detail.postDelayed(this::finish,650);
        }else{
            detail.setText("未保存，请从相册重新分享一张可读取的图片");
            button.setText("重新发送");button.setEnabled(true);
        }
    }
    @Override protected void onResume(){super.onResume();if(receiver!=null)explain();}
    @Override protected void onDestroy(){
        Channel.cancel(this);if(receiver!=null)receiver.destroy();
        super.onDestroy();
    }
}
