using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
// The manual, inside the window: topics on the left, short numbered steps and a small drawing on the right.
// It lies over the work without touching it, so it can be read during an analysis.

class Topic {
 public string Name,Intro;
 public string[] Steps,Notes;
 public Func<UIElement> Figure;
}

static class ManualText {
 public static readonly string Title=T.HowTo,Back=T.L("Voltar ao trabalho","Back to work"),Topics=T.L("Tópicos","Topics"),Figure=T.L("Desenho da tela","Illustration of the screen");
 public static readonly Topic[] All={
  new Topic{Name=T.L("Começar","Getting started"),Figure=Figures.Start,Intro=T.L("O MOV.3D descobre como a câmera se moveu num vídeo e leva isso para o After Effects.","MOV.3D finds out how the camera moved in a video and takes that to After Effects."),
   Steps=new[]{T.L("Arraste um vídeo ou um projeto para a janela, ou clique em Abrir… (Ctrl+O).","Drop a video or a project onto the window, or click Open… (Ctrl+O)."),T.L("Escolha o que rastrear: câmera, objetos, pessoas, profundidade ou normais. Um não depende do outro.","Choose what to track: camera, objects, people, depth or normals. They do not depend on each other."),T.L("Confira na prévia.","Check the preview."),T.L("Clique em Exportar.","Click Export.")},
   Notes=new[]{T.L("No primeiro rastreio o app pergunta onde salvar o projeto.","At the first tracking the app asks where to save the project."),T.L("Nos recentes, o X tira o projeto da lista. O projeto e o vídeo não são apagados.","In the recent list, the X removes the project from the list. The project and the video are not deleted."),T.L("Para mudar o idioma, use o menu Ajuda > Idioma.","To change the language, use Help > Language."),T.L("Na linha do tempo, cada camada aparece depois de rastreada. O olho só a esconde na prévia. Não muda o que é exportado.","On the timeline, each layer shows up once it is tracked. The eye only hides it in the preview. It does not change what is exported."),T.L("Para trocar a cor de uma camada, clique no quadradinho dela, na linha do tempo ou no alto do painel. Cor padrão volta à original.","To change the color of a layer, click its little square, on the timeline or at the top of the panel. Default color brings the original back."),T.L("O botão de repetir, ao lado de reproduzir, faz o vídeo recomeçar sozinho. Com um trecho marcado, repete só o trecho.","The loop button, beside play, starts the video over by itself. With a range marked, it repeats only the range."),T.L("Tudo é feito neste computador. Nenhum vídeo é enviado.","Everything happens on this computer. No video is uploaded.")}},
  new Topic{Name=T.L("Projeto","Project"),Figure=Figures.Project,Intro=T.L("O projeto (.mov3d) guarda num arquivo só o que foi rastreado: câmera, objetos, pessoas e o trecho.","The project (.mov3d) keeps what was tracked in one file: camera, objects, people and the range."),
   Steps=new[]{T.L("Abra um vídeo e rastreie. O app pergunta onde salvar o projeto.","Open a video and track. The app asks where to save the project."),T.L("Depois disso ele salva sozinho. Ctrl+S também salva.","From then on it saves by itself. Ctrl+S saves too."),T.L("Para continuar, dê dois cliques no projeto ou clique nele nos recentes.","To go on, double-click the project or click it in the recent list."),T.L("A casinha no alto volta para a tela inicial.","The house at the top goes back to the start screen.")},
   Notes=new[]{T.L("O vídeo não vai dentro do projeto. Ao mover, leve os dois juntos, ou o app pede para localizar o vídeo.","The video is not inside the project. When moving, take both together, or the app asks you to locate the video."),T.L("A profundidade é um vídeo .mov ao lado do projeto. O projeto guarda onde ele está. Ao mover, leve junto.","The depth map is a .mov video beside the project. The project remembers where it is. When moving, take it along."),T.L("Rastrear de novo só substitui o anterior quando termina bem.","Tracking again only replaces the earlier result when it ends well."),T.L("No menu Arquivo, Salvar projeto como… faz uma cópia com outro nome.","In the File menu, Save project as… makes a copy under another name."),T.L("Ctrl+Z desfaz: escolher, remover, renomear e trocar formato de objetos, o trecho, as partes de pessoas, as cores e cada rastreio. O menu Editar diz o que será desfeito.","Ctrl+Z undoes: picking, removing, renaming and reshaping objects, the range, the parts of people, colors and each tracking. The Edit menu says what will be undone."),T.L("Trocar o formato de um objeto não salva sozinho: o título ganha um *. Salve com Ctrl+S, ou responda na pergunta ao fechar.","Changing the shape of an object does not save by itself: the title gets a *. Save with Ctrl+S, or answer the question when closing."),T.L("Ao fechar ou abrir outro projeto, o histórico de desfazer recomeça.","Closing or opening another project starts the undo history afresh.")}},
  new Topic{Name=T.L("Escolher o trecho","Choosing a range"),Figure=Figures.Stretch,Intro=T.L("Quando só uma parte do vídeo interessa, trabalhe só nela. Fica mais rápido.","When only part of the video matters, work on that part alone. It is faster."),
   Steps=new[]{T.L("Pare no primeiro quadro que você quer e aperte I.","Stop on the first frame you want and press I."),T.L("Pare no último e aperte O.","Stop on the last one and press O."),T.L("Ou use os botões ao lado de Trecho, ou arraste as pontas da barra na régua.","Or use the buttons beside Range, or drag the ends of the bar on the ruler."),T.L("Para voltar, clique em Vídeo inteiro, ao lado do trecho, ou duas vezes na régua.","To go back, click Whole video beside the range, or double-click the ruler.")},
   Notes=new[]{T.L("O trecho vale para câmera, objetos, pessoas, profundidade e normais.","The range applies to camera, objects, people, depth and normals."),T.L("Ele é guardado no projeto. Fora dele a linha do tempo fica escura.","It is kept in the project. Outside it the timeline is darker."),T.L("Mudar o trecho não muda o que já foi rastreado: rastreie de novo.","Changing the range does not change what was already tracked: track again.")}},
  new Topic{Name=T.L("Rastrear a câmera","Tracking the camera"),Figure=Figures.Camera,Intro=T.L("A câmera precisa se mover numa cena parada e com detalhes.","The camera has to move through a still scene with detail in it."),
   Steps=new[]{T.L("Clique em Rastrear câmera.","Click Track camera."),T.L("Espere as etapas terminarem. Cancelar análise não grava nada.","Wait for the steps to finish. Cancel analysis saves nothing."),T.L("Veja no painel Propriedades quantos quadros foram medidos.","See in the Properties panel how many frames were measured."),T.L("Reproduza e olhe se as cruzes acompanham o cenário.","Play it and see whether the crosses stick to the scene.")},
   Notes=new[]{T.L("Quadro sem medida fica sem câmera. O app não inventa a posição.","A frame that was not measured has no camera. The app does not make up the position."),T.L("Câmera no tripé que só gira: o resultado guarda só o giro.","Camera on a tripod that only turns: the result keeps the rotation only."),T.L("Pessoas são ignoradas. Se ocupam muito a imagem, o app avisa: confira.","People are ignored. If they fill much of the picture, the app warns you: check it."),T.L("Rastros mostra por onde cada ponto passou nos últimos 12 quadros. Onde o ponto não foi visto, o rastro para. Projeto antigo: rastreie de novo.","Trails show where each point went in the last 12 frames. Where a point was not seen, its trail stops. Older project: track again."),T.L("Na linha do tempo, o desenho da camada Câmera é a quantidade de pontos usados em cada quadro. Pare o mouse sobre ele para ver o número.","On the timeline, the shape on the Camera layer is the number of points used on each frame. Rest the mouse on it to see the number."),T.L("Câmera neste quadro, no painel, mostra Position e Orientation com os mesmos números do script do After.","Camera on this frame, in the panel, shows Position and Orientation with the same numbers as the After Effects script.")}},
  new Topic{Name=T.L("Zoom e cena 3D","Zoom and 3D scene"),Figure=Figures.Camera,Intro=T.L("Olhe de perto a prévia, ou veja por fora o que foi rastreado. Nada disso muda o projeto.","Look closely at the preview, or see what was tracked from outside. None of this changes the project."),
   Steps=new[]{T.L("Gire a roda do mouse sobre o vídeo para aproximar no ponto do cursor. De ajustado à janela até 800%.","Turn the mouse wheel over the video to zoom at the pointer. From fit in window up to 800%."),T.L("Para mover, use a ferramenta Mover a vista (H), segure espaço e arraste, ou arraste com o botão do meio.","To move, use Move the view (H), hold space and drag, or drag with the middle button."),T.L("Exibir > Ajustar à janela (Shift+/) volta ao normal.","View > Fit in window (Shift+/) goes back."),T.L("Com a câmera rastreada, abra a aba Cena 3D.","With the camera tracked, open the 3D scene tab.")},
   Notes=new[]{T.L("Lupa (Z): clique aproxima, Alt+clique afasta.","Zoom tool (Z): click to zoom in, Alt+click to zoom out."),T.L("A porcentagem no canto é o tamanho em relação ao vídeo original. A prévia tem até 960 pixels no lado maior: muito de perto, ela fica borrada.","The percentage in the corner is the size relative to the original video. The preview has at most 960 pixels on its long side: very close, it looks soft."),T.L("Na Cena 3D, arraste para girar, use o botão do meio ou Shift para mover e a roda para aproximar. Ajustar mostra tudo; Ver pela câmera olha como o vídeo.","In the 3D scene, drag to orbit, use the middle button or Shift to move and the wheel to zoom. Fit shows everything; Look through camera looks as the video does."),T.L("Os olhos das camadas valem na cena: a Câmera esconde pontos e caminho.","The layer eyes apply to the scene: Camera hides points and path.")}},
  new Topic{Name=T.L("Objetos","Objects"),Figure=Figures.Objects,Intro=T.L("Latas, garrafas, bolas e caixas podem virar nulos 3D. Não precisa rastrear a câmera antes.","Cans, bottles, balls and boxes can become 3D nulls. No need to track the camera first."),
   Steps=new[]{T.L("Vá a um quadro em que o objeto aparece bem.","Go to a frame where the object shows well."),T.L("Nas ferramentas à esquerda, abra Encontrar objetos e clique no botão do painel, ou use Escolher objeto no vídeo e clique nele.","In the tools on the left, open Find objects and click the button in the panel, or use Pick object in video and click it."),T.L("Selecione cada um e confira o nome e o formato no painel.","Select each one and check its name and shape in the panel."),T.L("Clique em Rastrear objetos, no painel.","Click Track objects, in the panel."),T.L("A caixa Malha, acima do vídeo, desenha o formato para conferir o encaixe.","The Mesh checkbox above the video draws the shape, to check the fit.")},
   Notes=new[]{T.L("Nada é seguido sem você escolher.","Nothing is followed unless you pick it."),T.L("A distância pode ser medida ou estimada. O painel do objeto diz qual.","The distance can be measured or estimated. The object panel says which."),T.L("Em garrafas e copos, a inclinação pode errar uns 20 graus. Na bola o giro é aproximado.","On bottles and cups, the tilt can be off by about 20 degrees. On a ball the rotation is approximate."),T.L("Malha apagada e faixa clara na linha do tempo querem dizer posição estimada, não medida.","A faded mesh and a pale stretch on the timeline mean an estimated position, not a measured one."),T.L("Sem a câmera rastreada, a câmera fica parada no After e só o objeto se move. Ele acompanha a imagem do mesmo jeito.","Without a tracked camera, the camera stays still in After Effects and only the object moves. It still follows the picture."),T.L("Vai usar câmera e objetos juntos? Rastreie a câmera primeiro. Se ela mudar, rastreie os objetos de novo.","Using camera and objects together? Track the camera first. If it changes, track the objects again.")}},
  new Topic{Name=T.L("Superfície","Surface"),Figure=Figures.Surface,Intro=T.L("Para trocar a tela de uma TV ou de um celular, uma placa ou um quadro. Não precisa rastrear a câmera antes.","To replace the screen of a TV or phone, a sign or a picture. No need to track the camera first."),
   Steps=new[]{T.L("Vá a um quadro nítido em que a superfície aparece bem.","Go to a sharp frame where the surface shows well."),T.L("Abra a ferramenta Superfície, à esquerda, clique em Marcar superfície e depois nos quatro cantos. Arraste um canto para acertar; a lupa mostra o pixel.","Open the Surface tool, on the left, click Mark a surface and then the four corners. Drag a corner to adjust; the magnifier shows the pixel."),T.L("Escolha Superfície inteira (cartaz, placa) ou Só a borda (tela ligada, com reflexo ou lisa).","Choose Whole surface (poster, sign) or Edge only (screen that is on, reflective or blank)."),T.L("Clique em Rastrear superfície.","Click Track surface."),T.L("Se um canto escorregou, arraste-o naquele quadro e clique em Rastrear de novo.","If a corner slipped, drag it on that frame and click Track again.")},
   Notes=new[]{T.L("Cantos podem ficar fora da imagem: diminua o zoom com a roda do mouse.","Corners may lie outside the picture: zoom out with the mouse wheel."),T.L("Quadro sem medida fica vazio. No After, a camada some nele.","A frame without a measure stays empty. In After Effects the layer disappears there."),T.L("Só a borda precisa de uma borda visível em pelo menos três lados, como a moldura de uma TV.","Edge only needs a visible border on at least three sides, like the bezel of a TV."),T.L("No After, abra a pré-composição Superfície (troque aqui) e coloque o seu vídeo no lugar do sólido. A grade some sozinha.","In After Effects, open the Surface (replace here) pre-composition and put your video in place of the solid. The grid hides by itself."),T.L("Superfícies não vão para o Blender nem para o Fusion.","Surfaces do not go to Blender or Fusion.")}},
  new Topic{Name=T.L("Pessoas","People"),Figure=Figures.People,Intro=T.L("Pontos de rosto, mãos e corpo. Não precisa rastrear a câmera antes.","Points of face, hands and body. No need to track the camera first."),
   Steps=new[]{T.L("Abra a ferramenta de pessoas, à esquerda, e marque Rosto, Mãos e Corpo como quiser.","Open the people tool, on the left, and check Face, Hands and Body as you like."),T.L("Clique em Rastrear pessoas.","Click Track people."),T.L("Cada parte encontrada tem uma caixa: marcada, ela aparece na prévia e é exportada.","Each part found has a checkbox: checked, it shows in the preview and is exported.")},
   Notes=new[]{T.L("A distância de cada ponto é estimada pelo tamanho na imagem.","The distance of each point is estimated from its size in the picture."),T.L("Quadro em que a parte não foi vista fica vazio.","Frames where the part was not seen stay empty."),T.L("Pontos de pessoas não têm malha.","People points have no mesh."),T.L("Vai usar câmera e pessoas juntas? Rastreie a câmera primeiro.","Using camera and people together? Track the camera first.")}},
  new Topic{Name=T.L("Profundidade","Depth"),Figure=Figures.Depth,Intro=T.L("Um vídeo em cinza: branco é perto, preto é longe. Não precisa rastrear a câmera antes.","A gray video: white is near, black is far. No need to track the camera first."),
   Steps=new[]{T.L("Abra a ferramenta de profundidade, à esquerda. Na primeira vez, clique em Baixar a IA (117 MB).","Open the depth tool, on the left. The first time, click Download the depth AI (117 MB)."),T.L("Escolha Normal (mais rápido) ou Detalhado (mais lento).","Choose Normal (faster) or Detailed (slower)."),T.L("Clique em Criar mapa de profundidade.","Click Create depth map."),T.L("O vídeo (.mov, ProRes 4444) é criado ao lado do projeto, com o nome dele.","The video (.mov, ProRes 4444) is created beside the project, under its name.")},
   Notes=new[]{T.L("Os valores são relativos. Não são metros.","The values are relative. They are not meters."),T.L("No After, a camada entra desligada: ligue quando quiser usar.","In After Effects, the layer comes in switched off: turn it on when you want it."),T.L("Se o projeto usa gerenciamento de cor, marque Preservar RGB em Interpretar material, na aba Cor. O script não faz isso sozinho.","If the project uses color management, turn on Preserve RGB in Interpret Footage, Color tab. The script cannot do that itself."),T.L("A profundidade não vai para o Blender nem para o Fusion.","Depth does not go to Blender or Fusion.")}},
  new Topic{Name=T.L("Normais","Normals"),Figure=Figures.Normals,Intro=T.L("Um vídeo colorido que diz para que lado cada superfície está virada. Serve para reiluminar o vídeo no After ou no DaVinci. Não precisa rastrear a câmera antes.","A colored video that says which way each surface faces. It is for relighting the video in After Effects or DaVinci. No need to track the camera first."),
   Steps=new[]{T.L("Abra a ferramenta de normais, à esquerda. Na primeira vez, clique em Baixar a IA; o tamanho está no botão.","Open the normals tool, on the left. The first time, click Download the AI; the size is on the button."),T.L("Clique em Criar normais e espere as três etapas.","Click Create normals and wait for the three steps."),T.L("O vídeo (.mov, ProRes 4444) é criado ao lado do projeto, com o nome dele. A aba Normais mostra o resultado.","The video (.mov, ProRes 4444) is created beside the project, under its name. The Normals tab shows the result.")},
   Notes=new[]{T.L("Vermelho é para a direita, verde é para cima e azul é na direção da câmera.","Red is to the right, green is up and blue is towards the camera."),T.L("Se a câmera já foi rastreada, a lente dela é usada. Rastreie a câmera antes para um resultado melhor.","If the camera was tracked, its lens is used. Track the camera first for a better result."),T.L("No After, a camada entra desligada. Deixe o projeto sem gerenciamento de cor, ou marque Preservar RGB em Interpretar material, na aba Cor.","In After Effects, the layer comes in switched off. Leave the project without color management, or turn on Preserve RGB in Interpret Footage, Color tab."),T.L("As normais não vão para o Blender nem para o Fusion pelo script.","The script does not take normals to Blender or Fusion.")}},
  new Topic{Name=T.L("Exportar para o After","Exporting to After Effects"),Figure=Figures.Export,Intro=T.L("O app cria um script que monta a composição no After Effects.","The app writes a script that builds the composition in After Effects."),
   Steps=new[]{T.L("Abra a aba Exportar, escolha After Effects e marque o que vai junto.","Open the Export tab, choose After Effects and check what goes along."),T.L("Clique em Exportar e escolha onde salvar.","Click Export and choose where to save."),T.L("No After, abra Arquivo > Scripts > Executar arquivo de script.","In After Effects, open File > Scripts > Run Script File."),T.L("Escolha o arquivo .jsx.","Choose the .jsx file.")},
   Notes=new[]{T.L("Vêm o vídeo, a câmera animada e um nulo por ponto, objeto ou parte de pessoa.","You get the video, the animated camera and one null per point, object or part of a person."),T.L("Onde faltou medida há um marcador sem medida.","Where a measure is missing there is a \"not measured\" marker."),T.L("O wireframe são camadas de forma 3D presas ao nulo, bloqueadas e como guia: não saem no render. Mostra também o lado de trás.","The wireframe is made of 3D shape layers parented to the null, locked and set as guides: they do not render. It shows the back side too."),T.L("O vídeo original precisa continuar no lugar, ou o script pergunta onde está.","Keep the original video where it is, or the script asks for it.")}},
  new Topic{Name=T.L("Blender e Fusion","Blender and Fusion"),Figure=Figures.Others,Intro=T.L("O mesmo rastreio também vai para o Blender e para o DaVinci Resolve.","The same track also goes to Blender and to DaVinci Resolve."),
   Steps=new[]{T.L("Na aba Exportar, escolha Blender ou Fusion e clique em Exportar.","On the Export tab, choose Blender or Fusion and click Export."),T.L("Blender 4.2 ou mais novo: aba Scripting, Abrir, Executar.","Blender 4.2 or newer: Scripting > Open > Run Script."),T.L("Fusion: arraste o arquivo .setting para a área de nós.","Fusion: drag the .setting file onto the node area.")},
   Notes=new[]{T.L("No Blender a malha dos objetos já vai junto, em arame e fora do render.","Blender already gets the object meshes, as wireframe and left out of the render."),T.L("No Fusion não há malha. Deixe a linha do tempo com o mesmo fps do vídeo.","Fusion gets no mesh. Set the timeline to the same fps as the video.")}},
  new Topic{Name=T.L("Atalhos","Shortcuts"),Figure=Figures.Keys,Intro=T.L("Com a janela do MOV.3D em uso:","With the MOV.3D window active:"),
   Steps=new string[0],
   Notes=new[]{T.L("Espaço: reproduz ou pausa. Segurado, arrasta a vista.","Space: play or pause. Held, it drags the view."),T.L("V: seleção. H: mover a vista. Z: lupa. Shift+/: ajustar à janela.","V: select. H: move the view. Z: zoom. Shift+/: fit in window."),T.L("Ctrl+O: abre um vídeo ou projeto.","Ctrl+O: opens a video or project."),T.L("Setas: um quadro. Shift com setas: dez quadros.","Arrows: one frame. Shift with arrows: ten frames."),T.L("Home e End: começo e fim do vídeo.","Home and End: start and end of the video."),T.L("I e O: começo e fim do trecho.","I and O: start and end of the range."),T.L("Ctrl+S: salva o projeto.","Ctrl+S: saves the project."),T.L("Ctrl+Z: desfaz. Ctrl+Shift+Z ou Ctrl+Y: refaz.","Ctrl+Z: undo. Ctrl+Shift+Z or Ctrl+Y: redo."),T.L("F1: abre e fecha este manual. Esc: fecha.","F1: opens and closes this manual. Esc: closes it.")}},
  new Topic{Name=T.L("Se algo der errado","Troubleshooting"),Figure=Figures.Trouble,Intro=T.L("As causas mais comuns:","The most common causes:"),
   Steps=new string[0],
   Notes=new[]{T.L("Pouca textura: paredes lisas e céu não dão pontos para seguir.","Little texture: plain walls and sky give no points to follow."),T.L("A câmera quase não se moveu: ainda dá para rastrear objetos com a câmera parada.","The camera barely moved: you can still track objects with a still camera."),T.L("A câmera se perdeu: muita coisa em movimento, fumaça, desfoque ou cortes. Escolha um trecho mais curto.","The camera got lost: lots of motion, smoke, blur or cuts. Choose a shorter range."),T.L("Objeto que não segue: escolha-o num quadro em que aparece inteiro, ou troque o formato.","An object that will not follow: pick it on a frame where it shows whole, or change the shape."),T.L("Disco cheio: libere espaço. A prévia, a profundidade e as normais usam disco.","Disk full: free some space. The preview, depth and normals use disk space."),T.L("Sem placa de vídeo compatível o app usa o processador, bem mais devagar.","Without a compatible graphics card the app uses the processor, much more slowly."),T.L("Pasta que não aceita gravação: o app pede outro lugar para o projeto.","Read-only folder: the app asks for another place for the project.")}},
 };
}

// Small drawings made of the controls and lines of the program. No pictures of people or videos.
static class Figures {
 static Border Frame(UIElement content){
  return new Border{Background=Theme.Back,BorderBrush=Theme.Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(16),HorizontalAlignment=HorizontalAlignment.Left,Child=content,IsHitTestVisible=false};
 }
 static StackPanel Row(params UIElement[] items){
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  foreach(FrameworkElement i in items){if(row.Children.Count>0)i.Margin=new Thickness(10,0,0,0);i.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(i);}
  return row;
 }
 static Button Fake(string text,bool primary=false){var b=Theme.Button(text,null,28,primary);b.Focusable=false;return b;}
 static CheckBox Box(string text,bool on){var c=Theme.Check(text);c.IsChecked=on;c.MinHeight=24;c.Focusable=false;return c;}
 static Path Draw(string data,Brush color,double width=1.6,Brush fill=null){
  return new Path{Data=Geometry.Parse(data),Stroke=color,StrokeThickness=width,Fill=fill,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
 }
 static Canvas Picture(double w,double h,params UIElement[] items){
  var c=new Canvas{Width=w,Height=h};
  foreach(var i in items)c.Children.Add(i);
  return c;
 }
 static T At<T>(T element,double x,double y) where T:UIElement{Canvas.SetLeft(element,x);Canvas.SetTop(element,y);return element;}
 static Rectangle Rect_(double w,double h,Brush fill,double radius=3){return new Rectangle{Width=w,Height=h,Fill=fill,RadiusX=radius,RadiusY=radius};}

 public static UIElement Start(){
  var drop=new Grid{Width=260,Height=92};
  drop.Children.Add(new Rectangle{Stroke=Theme.Dash,StrokeThickness=2,StrokeDashArray=new DoubleCollection{4,3},RadiusX=8,RadiusY=8,Fill=Theme.Panel});
  var inside=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  var icon=Theme.Icon(Theme.Film,28,Theme.Accent);icon.HorizontalAlignment=HorizontalAlignment.Center;inside.Children.Add(icon);
  var text=Theme.Label(T.DropTitle,13,null,true);text.TextAlignment=TextAlignment.Center;inside.Children.Add(text);drop.Children.Add(inside);
  return Frame(Row(drop,Theme.Icon(Theme.Arrow,22,Theme.Muted),Fake(T.Track,true)));
 }
 public static UIElement Project(){
  return Frame(Row(Theme.Icon(Theme.House,22,Theme.Muted),Theme.Icon(Theme.Film,28,Theme.Accent),Theme.Label("cena01.mov3d",13,null,true),Fake(T.SaveProjectAs)));
 }
 public static UIElement Stretch(){
  // The ruler with the two ends of the chosen stretch.
  return Frame(Picture(380,54,
   At(Rect_(380,30,Theme.Header,0),0,18),At(Rect_(216,4,Theme.Range,0),86,44),At(Rect_(4,12,Theme.Range,0),86,36),At(Rect_(4,12,Theme.Range,0),298,36),
   At(Theme.Label("I",12,Theme.Text,true),86,0),At(Theme.Label("O",12,Theme.Text,true),296,0)));
 }
 public static UIElement Camera(){
  var crosses=new System.Text.StringBuilder();
  foreach(var p in new[]{"24,22","58,70","96,34","131,88","170,27","205,66","232,40","47,96","150,56","218,98"}){
   var v=p.Split(',');int x=int.Parse(v[0]),y=int.Parse(v[1]);
   crosses.Append("M"+(x-4)+","+y+"h8M"+x+","+(y-4)+"v8");
  }
  return Frame(Picture(256,116,Rect_(256,116,Theme.Panel,4),Draw("M0,86 L256,70 M90,80 L60,116 M180,75 L230,116",Theme.Line),Draw(crosses.ToString(),Theme.Points,1.3)));
 }
 public static UIElement Objects(){
  // A cylinder in wire and the corners that mark a chosen object.
  return Frame(Row(Picture(120,130,
    Draw("M30,30 a30,10 0 1 0 60,0 a30,10 0 1 0 -60,0 M30,100 a30,10 0 0 0 60,0 M30,65 a30,10 0 0 0 60,0 M30,30 v70 M90,30 v70 M45,39 v70 M60,40 v70 M75,39 v70",Theme.Objects[0],1.2),
    Draw("M16,26 v-12 h12 M104,26 v-12 h-12 M16,106 v12 h12 M104,106 v12 h-12",Theme.Objects[1])),
   new StackPanel{Children={Fake(T.FindObjects),Gap(Fake(T.PickObject)),Gap(Box(T.Mesh,true))}}));
 }
 public static UIElement Surface(){
  // A screen seen at an angle, with its grid and four corners.
  return Frame(Row(Picture(200,120,
    Draw("M24,30 L176,14 L168,100 L34,88 Z",Theme.Surfaces[0],1.6),
    Draw("M62,26 L68,91 M100,22 L101,94 M138,18 L135,97 M27,45 L174,36 M29,60 L172,57 M31,74 L170,79",Theme.Surfaces[0],.7),
    Draw("M24,30h.1M176,14h.1M168,100h.1M34,88h.1",Theme.Surfaces[0],8)),
   new StackPanel{Children={Fake(T.MarkSurface),Gap(Fake(T.TrackSurface,true))}}));
 }
 static FrameworkElement Gap(FrameworkElement e){e.Margin=new Thickness(0,8,0,0);return e;}
 public static UIElement People(){
  var figure=Picture(90,120,
   Draw("M45,8 a11,11 0 1 0 0.1,0 M45,30 V74 M45,40 L20,52 L10,76 M45,40 L70,52 L80,30 M45,74 L28,112 M45,74 L62,112",Theme.Bone,1.6),
   Draw("M20,52h.1M10,76h.1M70,52h.1M80,30h.1M28,112h.1M62,112h.1M45,40h.1M45,74h.1",Theme.Bone,6));
  return Frame(Row(figure,new StackPanel{Children={Row(Box(T.Face,true),Box(T.Hands,true),Box(T.Body,false)),Gap(Fake(T.TrackPeople))}}));
 }
 static RadioButton Dot(string text,bool on){var r=Theme.Radio(Theme.Label(text),text,"figure"+text,on);r.Focusable=false;return r;}
 public static UIElement Depth(){
  var floor=Rect_(200,110,new LinearGradientBrush(((SolidColorBrush)Theme.Dark).Color,((SolidColorBrush)Theme.Far).Color,90),4);
  var near=Rect_(36,70,Theme.Near,8);var far=Rect_(22,40,Theme.Far,6);
  return Frame(Row(Picture(200,110,floor,At(near,40,34),At(far,128,30)),new StackPanel{Children={Row(Dot(T.QualityFast,true),Dot(T.QualityHigh,false)),Gap(Fake(T.MakeDepth))}}));
 }
 public static UIElement Normals(){
  var ball=new Ellipse{Width=80,Height=80,Fill=Theme.NormalsTrack};
  return Frame(Row(Picture(200,110,Rect_(200,110,Theme.Field,4),At(ball,60,15)),Fake(T.MakeNormals)));
 }
 public static UIElement Export(){
  return Frame(new StackPanel{Width=300,Children={Box(T.ExportCaption,true),Box(T.Wireframe,true),Gap(Fake(T.ExportMenu,true))}});
 }
 public static UIElement Others(){return Frame(Row(Dot(T.Blender,true),Dot(T.FusionFull,false),Fake(T.ExportMenu,true)));}
 public static UIElement Keys(){
  var row=new WrapPanel{Width=380};
  foreach(var k in new[]{T.L("Espaço","Space"),"←","→","Home","End","I","O","F1","Esc","Ctrl+O","Ctrl+S","Ctrl+Z","Ctrl+Shift+Z"})
   row.Children.Add(new Border{Background=Theme.Fill,BorderBrush=Theme.Dash,BorderThickness=new Thickness(1,1,1,3),CornerRadius=new CornerRadius(5),MinWidth=34,Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,0,8,8),
    Child=new TextBlock{Text=k,Foreground=Theme.Text,HorizontalAlignment=HorizontalAlignment.Center}});
  return Frame(row);
 }
 public static UIElement Trouble(){
  var warning=Theme.Label(T.FailedTitle,13,Theme.Warn,true);
  var text=Theme.Label(T.ExitTexture,13);text.Margin=new Thickness(0,6,0,0);
  return Frame(new StackPanel{Width=300,Children={warning,text}});
 }
}

class Manual:Grid {
 readonly StackPanel list=new StackPanel{Margin=new Thickness(12)},page=new StackPanel{Margin=new Thickness(32,24,32,32),MaxWidth=640,HorizontalAlignment=HorizontalAlignment.Left};
 readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=true};
 public int Current;
 public Manual(Action close){
  Background=Theme.Back;
  ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(230)});ColumnDefinitions.Add(new ColumnDefinition());
  var back=Theme.Button(ManualText.Back,null,28);back.Margin=new Thickness(12);back.Click+=(s,e)=>close();
  var side=new DockPanel();
  DockPanel.SetDock(back,Dock.Bottom);side.Children.Add(back);
  side.Children.Add(new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Content=list});
  Children.Add(new Border{Background=Theme.Panel,BorderBrush=Theme.Line,BorderThickness=new Thickness(0,0,1,0),Child=side});
  scroll.Content=page;SetColumn(scroll,1);Children.Add(scroll);
  Show(0);
 }
 public void Focus_(){scroll.Focus();}
 public void Show(int index){
  Current=index;
  list.Children.Clear();
  var head=Theme.Label(ManualText.Title,15,null,true);head.Margin=new Thickness(4,4,0,12);list.Children.Add(head);
  for(int i=0;i<ManualText.All.Length;i++){
   int k=i;var b=Theme.Button(ManualText.All[i].Name,null,30,i==index);
   b.HorizontalContentAlignment=HorizontalAlignment.Left;
   if(i!=index){b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;}
   b.Margin=new Thickness(0,0,0,2);b.Click+=(s,e)=>{Show(k);Focus_();};list.Children.Add(b);
  }
  var topic=ManualText.All[index];
  page.Children.Clear();
  page.Children.Add(Theme.Label(topic.Name,22,null,true));
  var intro=Theme.Label(topic.Intro,14,Theme.Muted);intro.Margin=new Thickness(0,8,0,0);page.Children.Add(intro);
  for(int i=0;i<topic.Steps.Length;i++){
   var row=new DockPanel{Margin=new Thickness(0,i==0?16:10,0,0)};
   var number=new Border{Width=22,Height=22,CornerRadius=new CornerRadius(11),Background=Theme.Accent,VerticalAlignment=VerticalAlignment.Top,
    Child=new TextBlock{Text=(i+1).ToString(),Foreground=Theme.Dark,FontWeight=FontWeights.Bold,FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
   DockPanel.SetDock(number,Dock.Left);row.Children.Add(number);
   var text=Theme.Label(topic.Steps[i],14);text.Margin=new Thickness(12,1,0,0);text.VerticalAlignment=VerticalAlignment.Top;row.Children.Add(text);
   page.Children.Add(row);
  }
  var figure=(FrameworkElement)topic.Figure();figure.Margin=new Thickness(0,20,0,4);AutomationProperties.SetName(figure,ManualText.Figure);page.Children.Add(figure);
  foreach(var n in topic.Notes){
   var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
   var dot=new Ellipse{Width=5,Height=5,Fill=Theme.Muted,Margin=new Thickness(8,8,0,0),VerticalAlignment=VerticalAlignment.Top};
   DockPanel.SetDock(dot,Dock.Left);row.Children.Add(dot);
   var text=Theme.Label(n,13);text.Margin=new Thickness(12,0,0,0);row.Children.Add(text);
   page.Children.Add(row);
  }
  scroll.ScrollToTop();
 }
}

public partial class Studio {
 Manual manual;
 bool ManualOpen{get{return manual!=null&&manual.Visibility==Visibility.Visible;}}
 // The work is only hidden: nothing in it changes, and what is running goes on.
 void ShowManual(bool on){
  if(on==ManualOpen)return;
  if(on){
   Play(false);
   if(manual==null){manual=new Manual(()=>ShowManual(false)){Visibility=Visibility.Collapsed};Place(root,manual,2,0);Grid.SetRowSpan(manual,3);}
  }
  manual.Visibility=on?Visibility.Visible:Visibility.Collapsed;
  pages.Visibility=on?Visibility.Hidden:Visibility.Visible;
  if(on)manual.Focus_();
 }
}
