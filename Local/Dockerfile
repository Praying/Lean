FROM mcr.microsoft.com/dotnet/runtime:10.0-noble AS engine
LABEL python_version="3.12" target_framework="net10.0"
ENV PATH="/opt/python/bin:${PATH}" PYTHONNET_PYDLL=/opt/python/lib/libpython3.12.so.1.0 \
    DOTNET_ROOT=/usr/share/dotnet MPLBACKEND=Agg PYTHONDONTWRITEBYTECODE=1
RUN sed -i 's,http://,https://,g' /etc/apt/sources.list.d/ubuntu.sources && \
    apt-get update -qq && apt-get install -y --no-install-recommends libpangoft2-1.0-0 fonts-dejavu-core fonts-wqy-microhei && \
    rm -rf /var/lib/apt/lists/*
COPY python/ /opt/python/
RUN ln -s /opt/python/bin/python3.12 /usr/local/bin/python && \
    printf '#!/bin/sh\nexec python -m pip "$@"\n' >/opt/python/bin/pip && chmod +x /opt/python/bin/pip
# CLI mount points retain their historic names; the binaries are Release builds.
WORKDIR /Lean/Launcher/bin/Debug
COPY engine/ ./
COPY report/ /Lean/Report/bin/Debug/
RUN mkdir -p /Lean/Optimizer.Launcher/bin/Debug /Lean/DownloaderDataProvider/bin/Debug && \
    for dir in /Lean/Optimizer.Launcher/bin/Debug /Lean/DownloaderDataProvider/bin/Debug /Lean/Report/bin/Debug; do \
      cp -rs "$PWD"/* "$dir/"; done
ENTRYPOINT ["dotnet", "QuantConnect.Lean.Launcher.dll"]

FROM engine AS research
COPY notebook/ /opt/python/lib/python3.12/site-packages/
COPY start.sh ./start.sh
ENV PYTHONPATH=/Lean/Launcher/bin/Debug
RUN mkdir -p /root/.ipython/profile_default/startup && ln -s "$PWD/start.py" /root/.ipython/profile_default/startup/start.py
EXPOSE 8888
ENTRYPOINT ["./start.sh"]
