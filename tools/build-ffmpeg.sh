#!/usr/bin/env bash
# Ixcham FFmpeg (Windows x64, statik) — faqat KA Screen Recorder'ga kerakli qismlar.
# Ubuntu'da mingw-w64 bilan kross-kompilyatsiya. Natija: out/ffmpeg.exe
#
# Ichida: H.264 kodlovchilar (x264, NVIDIA NVENC, AMD AMF, Media Foundation — Intel va boshqalar),
# AAC ovoz, MKV/MP4/WAV, kerakli filtrlar (scale, pad, afftdn, amix ...). Boshqa hammasi o'chirilgan.
set -euo pipefail

FFMPEG_BRANCH="${FFMPEG_BRANCH:-release/8.0}"
ROOT="$(pwd)/ffbuild"
PREFIX="$ROOT/prefix"
HOST=x86_64-w64-mingw32
JOBS="$(nproc)"
mkdir -p "$ROOT" "$PREFIX/include" "$PREFIX/lib/pkgconfig" out
cd "$ROOT"

# --- x264 (8-bit) ---
git clone --depth 1 "${X264_URL:-https://code.videolan.org/videolan/x264.git}" x264
( cd x264 && ./configure --host=$HOST --cross-prefix=$HOST- --prefix="$PREFIX" \
    --enable-static --disable-cli --disable-opencl --bit-depth=8 --enable-strip \
  && make -j"$JOBS" && make install )

# --- NVIDIA NVENC sarlavhalari (faqat sarlavha, drayver ish vaqtida yuklanadi) ---
git clone --depth 1 https://github.com/FFmpeg/nv-codec-headers.git nvh
make -C nvh install PREFIX="$PREFIX"

# --- AMD AMF sarlavhalari ---
git clone --depth 1 --filter=blob:none --sparse https://github.com/GPUOpen-LibrariesAndSDKs/AMF.git amf
( cd amf && git sparse-checkout set amf/public/include )
mkdir -p "$PREFIX/include/AMF"
cp -r amf/amf/public/include/* "$PREFIX/include/AMF/"

# --- FFmpeg ---
git clone --depth 1 --branch "$FFMPEG_BRANCH" https://github.com/FFmpeg/FFmpeg.git ffmpeg
cd ffmpeg
export PKG_CONFIG_PATH="$PREFIX/lib/pkgconfig"
export PKG_CONFIG_LIBDIR="$PREFIX/lib/pkgconfig"
./configure \
  --prefix="$PREFIX" --arch=x86_64 --target-os=mingw32 --cross-prefix=$HOST- --enable-cross-compile \
  --pkg-config=pkg-config --pkg-config-flags=--static \
  --extra-cflags="-I$PREFIX/include -O2" --extra-ldflags="-L$PREFIX/lib -static -static-libgcc" \
  --disable-everything --disable-autodetect --disable-doc --disable-debug --disable-network \
  --disable-ffplay --disable-ffprobe --enable-ffmpeg \
  --enable-gpl --enable-libx264 --enable-ffnvcodec --enable-nvenc --enable-amf --enable-mediafoundation \
  --enable-w32threads --enable-d3d11va \
  --enable-avfilter --enable-swscale --enable-swresample \
  --enable-protocol=file,pipe \
  --enable-indev=lavfi \
  --enable-demuxer=rawvideo,wav,matroska,mov \
  --enable-muxer=matroska,mp4,null \
  --enable-decoder=rawvideo,wrapped_avframe,pcm_s16le,pcm_s24le,pcm_s32le,pcm_f32le,pcm_f64le,h264,aac \
  --enable-encoder=libx264,h264_nvenc,h264_amf,h264_mf,aac,rawvideo,wrapped_avframe,pcm_s16le \
  --enable-parser=h264,aac \
  --enable-bsf=h264_mp4toannexb,aac_adtstoasc,extract_extradata \
  --enable-filter=scale,format,pad,setsar,aresample,aformat,afftdn,volume,amix,anull,null,color,testsrc,anullsrc,sine
make -j"$JOBS"
$HOST-strip ffmpeg.exe
cp ffmpeg.exe ../../out/ffmpeg.exe
ls -la ../../out/ffmpeg.exe
