package es.frikiteca.app;

import android.graphics.*;
import android.text.TextUtils;
import android.view.*;
import android.widget.*;
import org.json.JSONObject;
import java.util.*;
import static es.frikiteca.app.Main.*;
import static es.frikiteca.app.Recommendations.*;

/** Interaction and layout of the recommendation card. */
final class Deck {
 static final int NO=0xffff5565,YES=0xff46e58e,ADD=0xff42baff,SKIP=0xffffda45,MENU=0xffb3ec51;
 final Main app;
 final Recommendations rec;
 final LinearLayout root,actions;
 final ScrollView scroll;
 final TextView subtitle;
 final Icon skip,menu,accept,reject,save;
 Pick current;
 View card;
 boolean moving,saving;
 final int slop;
 final class Icon extends View {
  final int color;
  final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
  final Path path=new Path();
  Icon(int c,String label,Runnable action){
   super(Deck.this.app);color=c;
   setContentDescription(label);setOnClickListener(v->action.run());setFocusable(true);
   setBackground(app.surface(BLACK,0));
   p.setStrokeCap(Paint.Cap.ROUND);p.setStrokeJoin(Paint.Join.ROUND);
  }
  @Override public CharSequence getAccessibilityClassName(){return Button.class.getName();}
  @Override protected void onDraw(Canvas canvas){
   super.onDraw(canvas);
   canvas.save();canvas.translate(getWidth()/2f,getHeight()/2f);
   float unit=Math.min(getWidth(),getHeight())/64f;canvas.scale(unit,unit);
   p.setStyle(Paint.Style.STROKE);p.setColor(color);p.setStrokeWidth(3.2f);
   path.reset();
   if(color==SKIP){
    path.moveTo(0,-16);path.lineTo(16,0);path.lineTo(0,16);path.lineTo(-16,0);path.close();
   }else if(color==MENU){
    canvas.drawRoundRect(-15,-15,15,15,3,3,p);p.setStrokeWidth(2.4f);
    canvas.drawLine(-7,-4,7,-4,p);canvas.drawLine(-7,4,7,4,p);
   }else if(color==ADD){
    canvas.scale(.78f,.78f);
    if(current!=null&&current.done){
     path.moveTo(-14,0);path.lineTo(-4,10);path.lineTo(15,-10);
    }else{
     path.moveTo(-8,-20);path.lineTo(8,-20);path.lineTo(8,2);path.lineTo(18,2);
     path.lineTo(0,21);path.lineTo(-18,2);path.lineTo(-8,2);path.close();
    }
   }else{
    p.setStyle(Paint.Style.FILL);p.setAlpha(25);canvas.drawCircle(0,0,27,p);
    p.setColor(color);p.setStyle(Paint.Style.STROKE);canvas.drawCircle(0,0,27,p);
    if(color==NO){canvas.drawLine(-9,-9,9,9,p);canvas.drawLine(-9,9,9,-9,p);}
    else{path.moveTo(-11,0);path.lineTo(-3,8);path.lineTo(12,-8);}
   }
   canvas.drawPath(path,p);canvas.restore();
  }
 }
 Deck(Recommendations r){
  rec=r;app=r.app;slop=ViewConfiguration.get(app).getScaledTouchSlop();
  root=app.box(false);root.setBackgroundColor(BLACK);app.pad(root,12,6);
  // The full-screen dialog has its own window, separate from Main's insets.
  root.setOnApplyWindowInsetsListener((v,insets)->{
   int side=app.dp(12),gap=app.dp(8);
   if(android.os.Build.VERSION.SDK_INT>=30){
    Insets safe=insets.getInsetsIgnoringVisibility(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
    v.setPadding(side+safe.left,gap+safe.top,side+safe.right,gap+safe.bottom);
   }else{
    v.setPadding(side+insets.getSystemWindowInsetLeft(),gap+insets.getSystemWindowInsetTop(),
      side+insets.getSystemWindowInsetRight(),gap+insets.getSystemWindowInsetBottom());
   }
   return insets;
  });
  LinearLayout header=app.add(root,app.box(true),-1,58,0,0);
  skip=app.add(header,new Icon(SKIP,"Saltar sin rechazar",()->decide(0)),52,52,0,0);
  LinearLayout center=app.add(header,app.box(false),0,-2,1,0);
  TextView title=app.add(center,app.text("Recomiéndame",19,WHITE,true),-1,-2,0,0);title.setGravity(Gravity.CENTER);
  subtitle=app.add(center,app.text("",13,MINT,false),-1,-2,0,2);subtitle.setGravity(Gravity.CENTER);
  center.setOnClickListener(v->rec.menu());
  menu=app.add(header,new Icon(MENU,"Menú de recomendaciones",rec::menu),52,52,0,0);
  rec.reference=rec.button(root,"",rec::selectSeed);
  scroll=app.add(root,new ScrollView(app),-1,0,1,6);
  scroll.setFillViewport(true);scroll.setOverScrollMode(View.OVER_SCROLL_NEVER);
  rec.content=app.box(false);rec.content.setGravity(Gravity.CENTER_VERTICAL);scroll.addView(rec.content);
  actions=app.add(root,app.box(true),-1,-2,0,8);
  reject=control(NO,"Rechazar",()->decide(-1));
  save=control(ADD,"Ya la he visto",this::markSeen);
  accept=control(YES,"Aceptar",()->decide(1));
  reset();
 }
 Icon control(int color,String label,Runnable action){
  LinearLayout col=app.add(actions,app.box(false),0,-2,1,0);col.setGravity(Gravity.CENTER_HORIZONTAL);
  return app.add(col,new Icon(color,label,action),66,66,0,0);
 }
 void reset(){
  if(card!=null)card.animate().cancel();
  current=null;card=null;moving=false;saving=false;
  skip.setEnabled(false);skip.setAlpha(.38f);actions.setVisibility(View.GONE);
 }
 void enable(){
  boolean ready=current!=null&&!moving&&!saving;
  for(Icon icon:new Icon[]{reject,accept,skip,save}){
   boolean on=ready&&(icon!=save||!current.done);
   icon.setEnabled(on);icon.setAlpha(on?1f:.45f);icon.invalidate();
  }
  menu.setEnabled(!moving&&!saving);
  save.setContentDescription(saving?"Guardando…":current!=null&&current.done?"Visto":"Ya la he visto");
 }
 void markSeen(){saveRecommendation(false);}
 void saveRecommendation(boolean like){
  if(current==null||moving||saving||current.done)return;
  final Pick x=current;saving=true;enable();
  JSONObject local=app.db.get(x.tab+"/"+x.id);
  if(local!=null){finishSave(x,local,like);return;}
  app.net.execute(()->{
   try{
    JSONObject f=Catalog.film(x.id,x.tab);
    app.runOnUiThread(()->finishSave(x,f,like));
   }catch(Exception e){app.runOnUiThread(()->{if(rec.active()&&current==x){saving=false;snap();enable();app.note("No se pudo añadir. Vuelve a intentarlo.");}});}
  });
 }
 boolean pending(JSONObject f){
  if(f==null||app.num(app.pref(f,"rate"))>0)return false;
  org.json.JSONArray episodes=f.optJSONArray("videos");
  return app.done(f)||(episodes!=null&&app.seen(episodes)>0);
 }
 void ratePending(){
  ArrayList<String> keys=new ArrayList<>();
  for(Map.Entry<String,JSONObject> entry:app.db.entrySet())if(pending(entry.getValue()))keys.add(entry.getKey());
  if(keys.isEmpty()){app.note("No tienes títulos vistos sin valorar.");return;}
  class Round {
   int index;
   boolean changed;
   void finish(){if(changed&&rec.active()){rec.added=true;rec.redraw(true);}}
   void next(){
    if(!rec.active())return;
    while(index<keys.size()){
     String key=keys.get(index++);
     JSONObject item=app.db.get(key);
     if(!pending(item))continue;
     rate(key,app.title(item),0,index+" de "+keys.size(),result->{
      if(result>0)changed=true;
      if(result<0)finish();else next();
     });
     return;
    }
    finish();app.note("Fin de la ronda de valoraciones.");
   }
  }
  new Round().next();
 }
 void rateSeen(Pick x){
  rate(x.tab+"/"+x.id,x.name,x.rate,null,result->{
   if(!rec.active()||current!=x)return;
   JSONObject f=app.db.get(x.tab+"/"+x.id);if(f!=null)x.own(app,f);
   saving=false;advance(x,0);
  });
 }
 void rate(String key,String name,int previous,String progress,java.util.function.IntConsumer done){
  android.app.Dialog dialog=new android.app.Dialog(app,android.R.style.Theme_Material_Dialog_NoActionBar);
  LinearLayout box=app.box(false);app.pad(box,12,16);box.setBackground(app.surface(BLACK,LINE));
  if(progress!=null)app.add(box,app.text("Valorar pendientes  ·  "+progress,14,MINT,true),-1,32,0,0).setGravity(Gravity.CENTER);
  TextView title=app.add(box,app.text(name,19,WHITE,true),-1,-2,0,2);
  title.setGravity(Gravity.CENTER);title.setMaxLines(2);title.setEllipsize(TextUtils.TruncateAt.END);
  app.add(box,app.text("¿Qué nota le das?",15,MUTED,false),-1,-2,0,6).setGravity(Gravity.CENTER);
  TextView number=app.add(box,app.text("",32,MINT,true),-1,-2,0,10);number.setGravity(Gravity.CENTER);
  LinearLayout row=app.add(box,app.box(true),-1,54,0,4);
  TextView confirm=app.add(box,app.button("Aceptar",()->{}),-1,46,0,8);
  class Stars {
   int selected=previous,result=-1;
   boolean saved;
   void preview(int score){
    number.setText((score==0?"—":String.valueOf(score))+" / 10");
    for(int i=0;i<row.getChildCount();i++){
     TextView star=(TextView)row.getChildAt(i);
     star.setTextColor(i<score?MINT:0xff656e70);
     star.setSelected(i<score);
    }
   }
   void choose(int score){
    selected=score;
    preview(score);
    confirm.setEnabled(score>0);
    confirm.setAlpha(score>0?1f:.45f);
   }
   void save(){
    if(saved||selected<1||!dialog.isShowing())return;
    JSONObject f=app.db.get(key);
    if(f==null){dialog.dismiss();return;}
    if(app.num(app.pref(f,"rate"))!=selected&&!app.record(f,"perfil",false,null,"rate="+selected))return;
    saved=true;result=selected;
    dialog.dismiss();
   }
  }
  Stars stars=new Stars();
  for(int i=1;i<=10;i++){
   final int value=i;
   TextView star=app.add(row,app.text("★",28,MINT,false),0,-1,1,0);
   star.setGravity(Gravity.CENTER);star.setSingleLine(true);star.setIncludeFontPadding(false);
   star.setAutoSizeTextTypeUniformWithConfiguration(12,31,1,android.util.TypedValue.COMPLEX_UNIT_DIP);
   star.setContentDescription(value+" de 10");star.setFocusable(true);
   star.setOnClickListener(v->stars.choose(value));
   star.setOnTouchListener((v,e)->{
    if(stars.saved)return true;
    int pos=(int)((v.getLeft()+e.getX())*10/row.getWidth());
    boolean inside=e.getX()+v.getLeft()>=0&&pos<10&&e.getY()>=0&&e.getY()<v.getHeight();
    if(e.getActionMasked()==MotionEvent.ACTION_CANCEL||!inside)stars.preview(stars.selected);
    else if(e.getActionMasked()==MotionEvent.ACTION_UP)row.getChildAt(pos).performClick();
    else stars.preview(pos+1);
    return true;
   });
  }
  stars.choose(previous);
  confirm.setOnClickListener(v->stars.save());
  confirm.setBackground(app.surface(MINT,0));confirm.setTextColor(BLACK);
  ScrollView content=new ScrollView(app);content.addView(box);dialog.setContentView(content);
  dialog.getWindow().setBackgroundDrawable(new android.graphics.drawable.ColorDrawable(Color.TRANSPARENT));
  if(progress!=null){
   LinearLayout actions=app.add(box,app.box(true),-1,46,0,10);
   app.add(actions,app.button("Salir",dialog::dismiss),0,-1,1,0);
   app.add(actions,app.button("Saltar",()->{stars.result=0;dialog.dismiss();}),0,-1,1,8);
  }
  dialog.setOnDismissListener(d->done.accept(stars.result));
  dialog.show();
  dialog.getWindow().setLayout(Math.min(app.dp(520),(int)(app.getResources().getDisplayMetrics().widthPixels*.95)),ViewGroup.LayoutParams.WRAP_CONTENT);
 }
 void finishSave(Pick x,JSONObject film,boolean like){
  if(app.isDestroyed())return;
  if(like?app.likeRecommendation(film,x.id,opinion(x,1)):app.markSeen(film)){
   if(like)x.opinion=1;
   rec.added=true;x.own(app,app.db.get(x.tab+"/"+x.id));
   if(!rec.active())app.render(true);
   else if(current==x){
    if(like){app.note("✓ En biblioteca · "+x.name);saving=false;advance(x,1);}
    else rateSeen(x);
    return;
   }
  }
  if(current==x){saving=false;snap();enable();}
 }
 String opinion(Pick x,int direction){return direction+"|"+x.tab+"|"+(x.series?"1":"0")+"|"+x.name.replace('|',' ');}
 void decide(int direction){
  if(direction>0){saveRecommendation(true);return;}
  if(current==null||moving||saving)return;
  final Pick x=current;
  if(direction!=0){
   if(!rec.event(x.id,opinion(x,direction))){snap();return;}
   x.opinion=direction;
  }
  advance(x,direction);
 }
 void advance(Pick x,int direction){
  rec.skipped.add(x.id);moving=true;enable();
  View old=card;
  old.animate().translationX(direction*root.getWidth()*1.25f).rotation(direction*12).alpha(0)
   .setDuration(direction==0?130:190).withEndAction(()->{
    if(rec.active()&&current==x){current=null;moving=false;enable();rec.redraw(false);}
   }).start();
 }
 void snap(){
  if(card!=null)card.animate().translationX(0).rotation(0).alpha(1).setDuration(150).start();
  accept.setScaleX(1);accept.setScaleY(1);reject.setScaleX(1);reject.setScaleY(1);
 }
 void attach(View target){
  target.setOnClickListener(v->{
   if(current!=null&&!saving&&!moving){Pick x=current;rec.dialog.dismiss();app.home(x.tab);app.load(x.id,false);}
  });
  target.setOnTouchListener(new View.OnTouchListener(){
   float startX,startY;boolean drag,canceled;
   @Override public boolean onTouch(View v,MotionEvent e){
    if(current==null||moving||saving)return true;
    float dx=e.getRawX()-startX,dy=e.getRawY()-startY;
    switch(e.getActionMasked()){
     case MotionEvent.ACTION_DOWN:
      startX=e.getRawX();startY=e.getRawY();drag=canceled=false;v.animate().cancel();return true;
     case MotionEvent.ACTION_MOVE:
      if(canceled)return true;
      if(!drag&&Math.abs(dy)>slop&&Math.abs(dy)>=Math.abs(dx)){canceled=true;return true;}
      if(!drag&&Math.abs(dx)>slop&&Math.abs(dx)>1.3f*Math.abs(dy)){
       drag=true;v.getParent().requestDisallowInterceptTouchEvent(true);
      }
      if(drag){
       float fraction=Math.min(1,Math.abs(dx)/Math.max(1,v.getWidth()*.26f));
       v.setTranslationX(dx);v.setRotation(dx*10/v.getWidth());v.setAlpha(1-.24f*fraction);
       for(Icon i:new Icon[]{accept,reject}){
        float s=1+((dx>0)==(i==accept)?.12f*fraction:0);i.setScaleX(s);i.setScaleY(s);
       }
      }
      return true;
     case MotionEvent.ACTION_UP:
      if(!canceled&&drag&&Math.abs(dx)>v.getWidth()*.26f&&Math.abs(dx)>Math.abs(dy)){
       decide(dx<0?-1:1);
      }else{
       snap();if(!drag&&!canceled&&Math.abs(dx)<slop&&Math.abs(dy)<slop)v.performClick();
      }
      return true;
     case MotionEvent.ACTION_POINTER_DOWN:case MotionEvent.ACTION_CANCEL:canceled=true;snap();return true;
     default:return true;
    }
   }
  });
 }
 TextView label(LinearLayout parent,String text,int size,int color){
  TextView l=rec.line(parent,text,size,color);l.setGravity(Gravity.CENTER);return l;
 }
 void show(Pick x){
  current=x;moving=false;saving=false;actions.setVisibility(View.VISIBLE);enable();
  rec.content.removeAllViews();scroll.scrollTo(0,0);
  LinearLayout page=app.add(rec.content,app.box(false),-1,-2,0,0);
  page.setGravity(Gravity.CENTER_HORIZONTAL);page.setBackground(app.surface(CARD,LINE));app.pad(page,12,12);
  card=page;attach(card);snap();
  int h=Math.max(150,Math.min(354,app.getResources().getConfiguration().screenHeightDp-438));
  JSONObject f=new JSONObject();try{f.put("id",x.id);}catch(Exception ignored){}
  app.poster(page,f,h*2/3,h);
  label(page,x.name,21,WHITE);
  label(page,x.score+" % de afinidad   ·   "+Catalog.tabs[x.tab]+(x.year>0?"   ·   "+x.year:""),15,MINT);
  label(page,"IMDb "+(x.imdb>0?String.format(Locale.getDefault(),"%.1f",x.imdb):"—")+" · "+(x.votes>0?String.format(Locale.getDefault(),"%,d votos",x.votes):"Sin recuento")+(x.minutes>0?" · "+x.minutes+" min"+(x.series?"/cap.":""):""),13,WHITE);
  List<String> tags=new ArrayList<>();for(String g:x.genres)tags.add(GENRES.getOrDefault(g,g));
  if(!x.studio.isEmpty())tags.add(x.studio);
  if(!tags.isEmpty())label(page,TextUtils.join(" · ",tags),13,MUTED);
  label(page,x.why,14,MINT);
  label(page,"Toca para ver la ficha",12,MUTED);
  page.setAlpha(.25f);page.animate().alpha(1).setDuration(140).start();
 }
}
