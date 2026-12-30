MOV.3D 0.5.0 · Build 7 | Windows 11 x64 with .NET Framework 4.8 or later (system component)

What it is: finds out how the camera moved in a video on this computer and takes the 3D camera, the points, the objects, the people and flat surfaces (screen replacement, After Effects only) to After Effects, Blender or Fusion. Everything is processed here; no video is uploaded.

Installation: open MOV3D-Setup.exe. Choose the install folder; the default is C:\Program Files\MOV3D, and the files go in the Build6 subfolder. For the default folder, Windows asks for administrator permission; in a folder of your own user, it does not. Then choose whether you want shortcuts in the Start menu and on the Desktop. A small window shows the progress and, at the end, a completion screen with the buttons "Open MOV.3D" or "Close". The app does not open by itself and nothing is downloaded. An old install in %LOCALAPPDATA%\MOV3D\Build6 is removed when the new one finishes in another folder; your preferences and the downloaded AIs stay.

Reinstalling: open the installer again. If the files are right it only checks them; if one is missing or changed it replaces the Build6 folder with a new one. MOV.3D has to be closed for that.

To remove it: open Settings > Apps > Installed apps, find MOV.3D and choose Uninstall. Your projects stay where you saved them. The downloaded AIs (depth and normals), your preferences and the recent list are in %LOCALAPPDATA%\MOV3D; delete that whole folder to remove everything.

How to open: Start menu > MOV.3D, "Open with" on a video, or double-click a project (.mov3d). There is one window: opening again brings it to the front. Open only videos and projects from a source you trust.

Projects: at the first tracking of a video, MOV.3D asks where to save the project (.mov3d). That one file keeps the camera, the objects, the people and the range; from then on it saves by itself. The video is not inside it, so move both together. The depth map and the normal map are videos of their own (.mov, ProRes 4444) beside the project. Files saved next to videos by earlier versions are not read anymore; none is deleted.

The window: menus at the top, tools on the left, the video in the middle, a layer below for each thing already tracked and the Properties and Export tabs on the right. The menus are also on the start screen. A tool on the left only opens its options in the panel; nothing runs until you press its button. The house at the top goes back to the start screen. Ctrl+Z undoes and Ctrl+Shift+Z (or Ctrl+Y) redoes, also from the Edit menu, while the project is open. The eye of a layer only hides it in the preview. Click the little square of a layer to change its color; it is kept in the project. The mouse wheel zooms the preview (up to 800%); the Move the view (H) and Zoom (Z) tools, or holding space, move and zoom; Shift+/ fits the window. Trails show the recent path of each point, the Camera layer draws the points used per frame and the panel shows the camera position and rotation as they go to After Effects. The Surface tool tracks a screen, a sign or a picture from its four corners; the After Effects script brings a pre-composition pinned on it, where you replace the solid with your video. The 3D scene tab shows the points, the camera path and the objects from outside. The loop button beside play starts the video (or the marked range) over by itself. Changing the shape of an object does not save by itself: the title shows a * and you are asked before leaving.

The manual is in the app: press F1 or click Help > Manual.

Normals: a colored video that says which way each surface faces, to relight the video in After Effects or DaVinci. Open the Normals tool on the left and click Create normals; if the camera was tracked, its lens is used. The After Effects script brings it in as a switched off layer. In After Effects, leave the project without color management, or preserve the RGB values of that video (Interpret Footage > Color), so the colors are not changed. Normals do not go to Blender or Fusion through the script.

The only things ever downloaded, and only if you ask, are two AIs from Hugging Face: depth (117 MB; model Video Depth Anything Small, Apache 2.0) and normals (76 MB; model Metric3D v2 Small, BSD 2-Clause, Copyright (c) 2024, Wei Yin and Mu Hu; ONNX conversion by onnx-community, marked CC0-1.0). Normals need both.

Licenses
MOV.3D GPL-3.0-or-later. Application sources and build.cmd included. Node.js 22.22.0 x64 and OpenCV.js @techstark/opencv-js 5.0.0-release.1 with local licenses.
Local AI: D-FINE M and SAM 2.1 Tiny, video version with memory (Apache 2.0), MediaPipe models (Apache 2.0) and ONNX Runtime 1.31.1 (MIT).
Uses FFmpeg 8.1.4, unmodified, as a separate program under LGPL 2.1 or later. https://ffmpeg.org/releases/ffmpeg-8.1.4.tar.xz
Source code, signature, license and build-ffmpeg.sh included. Built with LLVM-MinGW 20261215 UCRT. FFmpeg was built without networking and with few codecs (it reads common videos and writes only raw frames and ProRes). In an empty folder, copy the included sources and dependencies and run build.cmd on Windows to recreate the installer.

Support is optional. The Help menu has the Manual and the submenus Language, Licenses and Support (Support MOV.3D and LETR Pro open in the browser). Processing does not require support.
