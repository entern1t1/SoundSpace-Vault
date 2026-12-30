package com.xz1.musicvault;
import okhttp3.HttpUrl;
public class MusicVaultTest {
 static int n;
 static void check(boolean condition,String name){if(!condition)throw new AssertionError(name);n++;}
 public static void main(String[] args){
  check(MusicMeta.audio("01.FLAC"),"FLAC");
  check(!MusicMeta.audio("book.epub"),"not audio");
  check(!MusicMeta.audio("song.mp3.exe"),"extension check");
  check(MusicMeta.safe("A/B: C","unknown").equals("A_B_ C"),"sanitize");
  check(!MusicMeta.validSegment(".."),"no traversal");
  check(!MusicMeta.validSegment("A/B"),"no hidden folder");
  MusicMeta.Track t=new MusicMeta.Track(null,"01.FLAC",100,"Album Artist","Guest","Album","Song","01");
  check(t.artist.equals("Album Artist"),"album artist preferred");
  check(t.path().equals("Album Artist/Album/01.flac"),"album path");
  MusicMeta.Track unknown=new MusicMeta.Track(null,"demo.mp3",200,"","","","","");
  check(unknown.artist.equals(MusicMeta.UNKNOWN_ARTIST)&&unknown.album.equals(MusicMeta.UNKNOWN_ALBUM),"missing tags");
  DavClient dav=new DavClient("https://example.invalid/dav/Koofr/Music","dummy","dummy");
  check(dav.ROOT.toString().equals("https://example.invalid/dav/Koofr/Music/"),"root");
  HttpUrl artist=dav.child(dav.ROOT,"Artist",true);
  HttpUrl album=dav.child(artist,"Album",true);
  HttpUrl song=dav.child(album,"01.flac",false);
  check(song.toString().equals("https://example.invalid/dav/Koofr/Music/Artist/Album/01.flac"),"path joins");
  check(dav.samePath(dav.parent(album),artist),"parent");
  check(!dav.inside(HttpUrl.get("https://example.invalid/dav/Koofr/Books/")),"books isolated");
  check(!dav.inside(HttpUrl.get("https://evil.invalid/dav/Koofr/Music/")),"other host");
  check(!dav.inside(HttpUrl.get("https://example.invalid/dav/Koofr/Music/aa%2Fbb")),"encoded slash");
  check(!dav.inside(HttpUrl.get("https://example.invalid/dav/Koofr/Music/Artist/?other=1")),"query blocked");
  try{dav.child(album,"../song.flac",false);throw new AssertionError("traversal accepted");}catch(IllegalArgumentException expected){n++;}
  System.out.println(n+" offline music metadata and WebDAV path checks passed");
 }
}