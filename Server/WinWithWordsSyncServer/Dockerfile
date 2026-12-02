FROM amazoncorretto:11

RUN yum install -y shadow-utils curl && yum clean all

RUN mkdir -p /realtime-server/scripts
WORKDIR /realtime-server

ADD . /realtime-server
RUN sed -i 's/\r$//' /realtime-server/*.sh \
    && chmod +x /realtime-server/*.jar \
    && chmod +x /realtime-server/*.sh

RUN useradd --uid 1000 appl
RUN chown -R appl /realtime-server

USER appl

ENV scriptsPath=/realtime-server/scripts/
ENV SYNC_RELEASE_CONFIGURATION=release

EXPOSE 10140 10142

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD ["/realtime-server/healthcheck.sh"]

CMD ["java", "-jar", "server.jar"]
